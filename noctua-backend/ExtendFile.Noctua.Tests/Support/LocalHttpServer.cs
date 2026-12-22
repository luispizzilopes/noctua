using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Servidor HTTP local em porta efêmera para os testes da etapa HTTP: nunca a internet (RN-H10).</summary>
public sealed class LocalHttpServer : IDisposable
{
    public sealed record Received(string Method, string Path, string Query, string Body, IReadOnlyDictionary<string, string> Headers);

    private readonly HttpListener _listener = new();
    private readonly Func<Received, HttpListenerResponse, Task> _handler;
    private readonly CancellationTokenSource _stop = new();

    public int Port { get; }
    public string Url => $"http://127.0.0.1:{Port}";
    public List<Received> Requests { get; } = [];

    public LocalHttpServer(Func<Received, HttpListenerResponse, Task> handler)
    {
        _handler = handler;
        Port = FreePort();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Prefixes.Add($"http://localhost:{Port}/");
        _listener.Start();
        _ = Task.Run(LoopAsync);
    }

    public static LocalHttpServer Json(int status, string json)
        => new((_, response) =>
        {
            response.StatusCode = status;
            response.ContentType = "application/json";
            return Write(response, json);
        });

    public static async Task Write(HttpListenerResponse response, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        response.ContentLength64 = bytes.Length;
        await response.OutputStream.WriteAsync(bytes);
        response.Close();
    }

    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private async Task LoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception) when (_stop.IsCancellationRequested || !_listener.IsListening)
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
                    var body = await reader.ReadToEndAsync();
                    var headers = context.Request.Headers.AllKeys.Where(k => k is not null)
                        .ToDictionary(k => k!, k => context.Request.Headers[k] ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                    var received = new Received(context.Request.HttpMethod, context.Request.Url!.AbsolutePath, context.Request.Url.Query, body, headers);
                    lock (Requests)
                        Requests.Add(received);
                    await _handler(received, context.Response);
                }
                catch (Exception)
                {
                    // Cliente que desistiu (timeout) ou servidor encerrado: o teste olha o resultado do cliente.
                }
            });
        }
    }

    public void Dispose()
    {
        if (_stop.IsCancellationRequested)
            return;

        _stop.Cancel();
        _listener.Close();
    }
}
