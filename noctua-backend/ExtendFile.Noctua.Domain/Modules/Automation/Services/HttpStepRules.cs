using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Regras estruturais da requisição da etapa HTTP, usadas ao salvar a automação e pela prévia (RN-H02, RN-H06, RN-H14).</summary>
public static class HttpStepRules
{
    // Nome de header: token da RFC 9110.
    private static readonly Regex HeaderName = new(@"^[!#$%&'*+\-.^_`|~0-9A-Za-z]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex UrlScheme = new(@"^([A-Za-z][A-Za-z0-9+.\-]*):", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Confere e normaliza a requisição. Salva mesmo incompleta (URL vazia só bloqueia a ativação), mas recusa o que nunca
    /// funcionaria: método ou esquema inválido, header com nome inválido, body em GET, status fora de 100–599 (RN-H02, RN-H06).
    /// </summary>
    /// <param name="path">Caminho do campo da requisição (ex.: <c>steps[0].http</c>); os erros citam <c>{path}.url</c> etc.</param>
    public static StepHttp Validate(StepHttp source, string path, List<Error> errors)
    {
        if (!Enum.IsDefined(source.Method))
            errors.Add(AutomationErrors.Invalid($"{path}.method", "O método deve ser GET, POST, PUT, PATCH ou DELETE."));

        var url = source.Url?.Trim() ?? string.Empty;
        if (url.Length > StepHttp.MaxUrlLength)
            errors.Add(AutomationErrors.Invalid($"{path}.url", $"A URL deve ter no máximo {StepHttp.MaxUrlLength} caracteres."));
        else if (url.Length > 0 && !url.StartsWith('{'))
        {
            var scheme = UrlScheme.Match(url);
            if (scheme.Success && !scheme.Groups[1].Value.Equals("http", StringComparison.OrdinalIgnoreCase)
                               && !scheme.Groups[1].Value.Equals("https", StringComparison.OrdinalIgnoreCase)
                && !LooksLikeHostWithPort(url))
                errors.Add(AutomationErrors.Invalid($"{path}.url", "Só os esquemas http e https são aceitos na URL."));
            else if (!scheme.Success || LooksLikeHostWithPort(url))
                errors.Add(AutomationErrors.Invalid($"{path}.url", "Informe a URL completa, começando por http:// ou https://."));
        }

        var headers = CleanPairs(source.Headers, $"{path}.headers", "header", requireToken: true, errors);
        var query = CleanPairs(source.Query, $"{path}.query", "parâmetro", requireToken: false, errors);

        HttpBody? body = null;
        if (source.Body is { } b)
        {
            if (!Enum.IsDefined(b.Kind))
                errors.Add(AutomationErrors.Invalid($"{path}.body.kind", "O formato do body é inválido."));

            var form = CleanPairs(b.Form ?? [], $"{path}.body.form", "campo", requireToken: false, errors);
            var text = b.Kind == HttpBodyKind.Form ? null : b.Text;
            if (text is { Length: > StepHttp.MaxBodyLength })
                errors.Add(AutomationErrors.Invalid($"{path}.body.text", "O body é grande demais."));

            var empty = b.Kind == HttpBodyKind.Form ? form.Count == 0 : string.IsNullOrEmpty(text);
            if (!empty)
            {
                body = new HttpBody(b.Kind, text, b.Kind == HttpBodyKind.Form ? form : null);
                if (source.Method == HttpVerb.Get)
                    errors.Add(AutomationErrors.Invalid($"{path}.body", "O método GET não aceita body."));
            }
        }

        var accepted = (source.AcceptedStatuses ?? []).Distinct().Order().ToList();
        if (accepted.Any(s => s is < 100 or > 599))
            errors.Add(AutomationErrors.Invalid($"{path}.acceptedStatuses", "Os status aceitos devem estar entre 100 e 599."));

        if (source.TimeoutSeconds is < 1 or > StepHttp.MaxTimeoutSeconds)
            errors.Add(AutomationErrors.Invalid($"{path}.timeoutSeconds", $"O timeout deve estar entre 1 segundo e {StepHttp.MaxTimeoutSeconds / 60} minutos."));

        return new StepHttp(source.Method, url, headers, query, body, accepted, source.TimeoutSeconds, source.VerifyTls,
            source.StoreBody, source.RetryNonIdempotent);
    }

    // "localhost:3000/x" casa com o padrão de esquema ("localhost:"), mas é um host com porta sem esquema.
    private static bool LooksLikeHostWithPort(string url)
        => Regex.IsMatch(url, @"^[A-Za-z0-9.\-]+:\d+(/|$)", RegexOptions.CultureInvariant);

    private static List<HttpPair> CleanPairs(IReadOnlyList<HttpPair> pairs, string path, string what, bool requireToken, List<Error> errors)
    {
        var clean = new List<HttpPair>();
        if (pairs.Count > StepHttp.MaxPairs)
            errors.Add(AutomationErrors.Invalid(path, $"Use no máximo {StepHttp.MaxPairs} itens."));

        for (var i = 0; i < pairs.Count && i < StepHttp.MaxPairs; i++)
        {
            var name = pairs[i].Name?.Trim() ?? string.Empty;
            var value = pairs[i].Value ?? string.Empty;
            if (name.Length == 0 && value.Length == 0)
                continue;

            if (name.Length == 0)
                errors.Add(AutomationErrors.Invalid($"{path}[{i}].name", $"Informe o nome do {what}."));
            else if (requireToken && !HeaderName.IsMatch(name))
                errors.Add(AutomationErrors.Invalid($"{path}[{i}].name", $"\"{name}\" não é um nome de {what} válido."));

            if (value.Any(c => c is '\r' or '\n') && requireToken)
                errors.Add(AutomationErrors.Invalid($"{path}[{i}].value", $"O valor do {what} deve ter uma linha só."));

            clean.Add(new HttpPair(name, value));
        }

        return clean;
    }
}
