using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.Http;

/// <summary>
/// Monta a requisição de uma etapa HTTP: resolve os marcadores de qualquer instrução (RN-H03) e os segredos, só agora e sem
/// cache (RN-H04), e devolve junto a versão mascarada para exibição. Marcador ou segredo inexistente é erro de configuração.
/// Reaproveitado pela prévia e, depois, pelo polling e pelo callback.
/// </summary>
public sealed class HttpRequestBuilder
{
    public const string IdempotencyHeader = "Idempotency-Key";
    private const string DefaultUserAgent = "Noctua/1.0";

    private readonly ISecretResolver _secrets;

    public HttpRequestBuilder(ISecretResolver secrets)
    {
        _secrets = secrets;
    }

    /// <param name="context">Variáveis, <c>{item}</c>, saídas anteriores e hora; os segredos são resolvidos aqui.</param>
    /// <param name="idempotencyKey">Enviada como <c>Idempotency-Key</c>, salvo se o usuário já definiu um header assim.</param>
    public async Task<ErrorOr<HttpRequestMessageSpec>> BuildAsync(
        StepHttp http, RenderContext context, ISecretMasker masker, TimeSpan timeout, string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(http.Url))
            return Error.Validation("Step.Http.Url", "A etapa HTTP precisa de uma URL.");

        var names = http.Texts().SelectMany(SecretReferences.Extract).Distinct().ToList();
        var secrets = await _secrets.ResolveAsync(names, cancellationToken);
        if (secrets.IsError)
            return secrets.Errors;

        var real = context with { Secrets = secrets.Value };
        var shown = context with { Secrets = names.ToDictionary(n => n, _ => ISecretMasker.Replacement) };

        var errors = new List<Error>();
        var sent = Render(http, real, errors, masked: false, idempotencyKey);
        var display = Render(http, shown, new List<Error>(), masked: true, idempotencyKey);
        if (errors.Count > 0)
            return errors.DistinctBy(e => e.Description).ToList();

        if (!Uri.TryCreate(sent.Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return Error.Validation("Step.Http.Url", $"A URL \"{masker.Mask(display.Url)}\" não é uma URL http ou https válida.");

        var contentType = sent.Headers.FirstOrDefault(h => h.Name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))?.Value
                          ?? DefaultContentType(http.Body);
        var headers = sent.Headers.Where(h => !h.Name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)).ToList();
        if (!headers.Any(h => h.Name.Equals("User-Agent", StringComparison.OrdinalIgnoreCase)))
            headers.Add(new HttpPair("User-Agent", DefaultUserAgent));

        var shownHeaders = display.Headers.Where(h => !h.Name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)).ToList();

        return new HttpRequestMessageSpec(
            http.Method, sent.Url, headers, sent.Body, sent.Body is null ? null : contentType, timeout,
            http.VerifyTls, masker.Mask(display.Url), HttpHeaderPolicy.Display(shownHeaders).Select(h => h with { Value = masker.Mask(h.Value) }).ToList(),
            display.Body is null ? null : masker.Mask(display.Body));
    }

    private sealed record Rendered(string Url, List<HttpPair> Headers, string? Body);

    private static Rendered Render(StepHttp http, RenderContext context, List<Error> errors, bool masked, string? idempotencyKey)
    {
        string Text(string value) => Apply(value, context, errors, escape: null);

        var url = Text(http.Url.Trim());
        var query = http.Query.Select(q => $"{Uri.EscapeDataString(Text(q.Name))}={Uri.EscapeDataString(Text(q.Value))}").ToList();
        if (query.Count > 0)
            url += (url.Contains('?') ? "&" : "?") + string.Join('&', query);
        if (masked)
            url = url.Replace(Uri.EscapeDataString(ISecretMasker.Replacement), ISecretMasker.Replacement, StringComparison.Ordinal);

        var headers = http.Headers.Select(h => new HttpPair(Text(h.Name), Text(h.Value))).ToList();
        if (idempotencyKey is not null && !headers.Any(h => h.Name.Equals(IdempotencyHeader, StringComparison.OrdinalIgnoreCase)))
            headers.Add(new HttpPair(IdempotencyHeader, idempotencyKey));

        string? body = null;
        if (http.Body is { } b)
        {
            if (b.Kind == HttpBodyKind.Form)
            {
                body = string.Join('&', (b.Form ?? []).Select(f =>
                    $"{Uri.EscapeDataString(Text(f.Name))}={Uri.EscapeDataString(Text(f.Value))}"));
                if (masked)
                    body = body.Replace(Uri.EscapeDataString(ISecretMasker.Replacement), ISecretMasker.Replacement, StringComparison.Ordinal);
            }
            else
            {
                body = Text(b.Text ?? string.Empty);
            }
        }

        return new Rendered(url, headers, body);
    }

    private static string Apply(string text, RenderContext context, List<Error> errors, Func<string, string>? escape)
    {
        var rendered = InstructionRenderer.Render(text, context, escape);
        if (!rendered.IsError)
            return rendered.Value;

        errors.AddRange(rendered.Errors);
        return text;
    }

    private static string? DefaultContentType(HttpBody? body) => body?.Kind switch
    {
        HttpBodyKind.Json => "application/json",
        HttpBodyKind.Text => "text/plain; charset=utf-8",
        HttpBodyKind.Form => "application/x-www-form-urlencoded",
        _ => null
    };
}
