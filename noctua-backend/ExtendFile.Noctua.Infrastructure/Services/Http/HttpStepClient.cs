using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.Http;

/// <summary>
/// Envia a requisição de uma etapa HTTP (RN-H05, RN-H10). O destino é decidido <b>na conexão</b>: o <c>ConnectCallback</c> resolve
/// o DNS, consulta o <see cref="IDestinationGuard"/> para cada endereço e só então abre o socket no IP aprovado, o que cobre DNS
/// para IP privado, rebinding entre a checagem e o uso e cada redirect. Os redirects são seguidos aqui (até 5), sem proxy,
/// e a resposta é lida até 5 MB. Singleton: reaproveita as conexões.
/// </summary>
public sealed class HttpStepClient : IHttpStepClient, IDisposable
{
    private static readonly HashSet<string> ContentHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Content-Type", "Content-Length", "Content-Encoding", "Content-Language", "Content-Location", "Content-MD5", "Expires", "Last-Modified"
    };

    private readonly IDestinationGuard _guard;
    private readonly HttpClient _verifying;
    private readonly HttpClient _lenient;

    public HttpStepClient(IDestinationGuard guard)
    {
        _guard = guard;
        _verifying = Create(verifyTls: true);
        _lenient = Create(verifyTls: false);
    }

    public void Dispose()
    {
        _verifying.Dispose();
        _lenient.Dispose();
    }

    private HttpClient Create(bool verifyTls)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectCallback = ConnectAsync,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2)
        };

        if (!verifyTls)
            handler.SslOptions = new SslClientAuthenticationOptions { RemoteCertificateValidationCallback = (_, _, _, _) => true };

        return new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var port = context.DnsEndPoint.Port;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        if (addresses.Length == 0)
            throw new SocketException((int)SocketError.HostNotFound);

        DestinationVerdict? denied = null;
        Exception? last = null;
        foreach (var address in addresses)
        {
            var verdict = await _guard.CheckAddressAsync(host, port, address, cancellationToken);
            if (!verdict.Allowed)
            {
                denied ??= verdict;
                continue;
            }

            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, port), cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                socket.Dispose();
                last = exception;
            }
        }

        if (denied is not null && last is null)
            throw new DestinationBlockedException(denied.Reason);

        throw last ?? new SocketException((int)SocketError.HostUnreachable);
    }

    public async Task<HttpSendResult> SendAsync(HttpRequestMessageSpec request, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(request.Timeout);
        var clock = Stopwatch.StartNew();
        var client = request.VerifyTls ? _verifying : _lenient;

        try
        {
            return await SendCoreAsync(client, request, clock, limit.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HttpSendResult.Fail(HttpTransportError.Timeout, $"A requisição passou do tempo limite ({request.Timeout.TotalSeconds:0} s).");
        }
        catch (DestinationBlockedException blocked)
        {
            return HttpSendResult.Fail(HttpTransportError.DestinationBlocked, blocked.Message);
        }
        catch (HttpRequestException exception) when (Find<DestinationBlockedException>(exception) is { } blocked)
        {
            return HttpSendResult.Fail(HttpTransportError.DestinationBlocked, blocked.Message);
        }
        catch (HttpRequestException exception) when (Find<AuthenticationException>(exception) is { } tls)
        {
            return HttpSendResult.Fail(HttpTransportError.CertificateInvalid, $"O certificado do servidor não é válido: {tls.Message}");
        }
        catch (ResponseTooLargeException)
        {
            return HttpSendResult.Fail(HttpTransportError.ResponseTooLarge, $"Resposta grande demais (mais de {IHttpStepClient.MaxResponseBytes / 1024 / 1024} MB).");
        }
        catch (RedirectException redirect)
        {
            return HttpSendResult.Fail(redirect.Error, redirect.Message);
        }
        catch (HttpRequestException exception)
        {
            return HttpSendResult.Fail(HttpTransportError.Network, $"Falha de rede: {Describe(exception)}");
        }
        catch (SocketException exception)
        {
            return HttpSendResult.Fail(HttpTransportError.Network, $"Falha de rede: {exception.Message}");
        }
        catch (IOException exception)
        {
            return HttpSendResult.Fail(HttpTransportError.Network, $"Falha de rede: {exception.Message}");
        }
    }

    private async Task<HttpSendResult> SendCoreAsync(HttpClient client, HttpRequestMessageSpec spec, Stopwatch clock, CancellationToken token)
    {
        var uri = new Uri(spec.Url);
        var method = ToMethod(spec.Method);
        var body = spec.Body;
        var headers = spec.Headers.ToList();

        for (var hop = 0; ; hop++)
        {
            var verdict = await _guard.CheckUriAsync(uri, token);
            if (!verdict.Allowed)
                return HttpSendResult.Fail(HttpTransportError.DestinationBlocked, verdict.Reason);

            using var message = BuildMessage(method, uri, headers, body, spec.ContentType);
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token);

            if (!IsRedirect(response.StatusCode) || response.Headers.Location is null)
            {
                var text = await ReadBodyAsync(response, token);
                clock.Stop();
                return HttpSendResult.Ok(new HttpResponseSnapshot(
                    (int)response.StatusCode, Flatten(response), text, response.Content.Headers.ContentType?.MediaType, clock.ElapsedMilliseconds));
            }

            if (hop >= IHttpStepClient.MaxRedirects)
                throw new RedirectException(HttpTransportError.TooManyRedirects, $"O servidor encadeou mais de {IHttpStepClient.MaxRedirects} redirects.");

            var next = new Uri(uri, response.Headers.Location);
            if (next.Scheme is not ("http" or "https"))
                throw new RedirectException(HttpTransportError.DestinationBlocked, "O servidor redirecionou para um esquema que não é http nem https.");

            // 301/302/303 trocam POST por GET sem body; 307/308 repetem o método e o body (RFC 9110).
            if (response.StatusCode is HttpStatusCode.SeeOther
                || (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found && method == HttpMethod.Post))
            {
                method = HttpMethod.Get;
                body = null;
            }

            // Credenciais não seguem para outro host nem de https para http.
            if (!SameOrigin(uri, next))
                headers = headers.Where(h => !IsCredential(h.Name)).ToList();

            uri = next;
        }
    }

    private static HttpRequestMessage BuildMessage(HttpMethod method, Uri uri, IReadOnlyList<HttpPair> headers, string? body, string? contentType)
    {
        var message = new HttpRequestMessage(method, uri);
        foreach (var header in headers.Where(h => !ContentHeaders.Contains(h.Name)))
            message.Headers.TryAddWithoutValidation(header.Name, header.Value);

        if (body is not null)
        {
            var content = new StringContent(body, Encoding.UTF8);
            content.Headers.Remove("Content-Type");
            if (contentType is not null && !content.Headers.TryAddWithoutValidation("Content-Type", contentType))
                content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
            message.Content = content;
        }

        return message;
    }

    private static async Task<string> ReadBodyAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (response.Content.Headers.ContentLength > IHttpStepClient.MaxResponseBytes)
            throw new ResponseTooLargeException();

        await using var stream = await response.Content.ReadAsStreamAsync(token);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, token)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > IHttpStepClient.MaxResponseBytes)
                throw new ResponseTooLargeException();
        }

        return Decode(buffer.ToArray(), response.Content.Headers.ContentType?.CharSet);
    }

    private static string Decode(byte[] bytes, string? charset)
    {
        try
        {
            return (string.IsNullOrWhiteSpace(charset) ? Encoding.UTF8 : Encoding.GetEncoding(charset.Trim('"'))).GetString(bytes);
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8.GetString(bytes);
        }
    }

    private static IReadOnlyList<HttpPair> Flatten(HttpResponseMessage response)
        => response.Headers.Concat(response.Content.Headers)
            .Select(h => new HttpPair(h.Key, string.Join(", ", h.Value)))
            .ToList();

    private static bool IsRedirect(HttpStatusCode status)
        => status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;

    private static bool SameOrigin(Uri a, Uri b)
        => a.Scheme == b.Scheme && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) && a.Port == b.Port;

    private static bool IsCredential(string name)
        => name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
           || name.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
           || name.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase);

    private static HttpMethod ToMethod(HttpVerb verb) => verb switch
    {
        HttpVerb.Post => HttpMethod.Post,
        HttpVerb.Put => HttpMethod.Put,
        HttpVerb.Patch => HttpMethod.Patch,
        HttpVerb.Delete => HttpMethod.Delete,
        _ => HttpMethod.Get
    };

    private static T? Find<T>(Exception exception) where T : Exception
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            if (current is T match)
                return match;
            if (current.InnerException is null)
                break;
        }

        return null;
    }

    private static string Describe(HttpRequestException exception)
        => exception.InnerException?.Message is { Length: > 0 } inner ? inner : exception.Message;

    private sealed class DestinationBlockedException(string message) : Exception(message);

    private sealed class ResponseTooLargeException : Exception;

    private sealed class RedirectException(HttpTransportError error, string message) : Exception(message)
    {
        public HttpTransportError Error { get; } = error;
    }
}
