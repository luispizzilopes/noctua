using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

namespace ExtendFile.Noctua.Application.Modules.Execution.Http;

/// <summary>O retorno de uma etapa HTTP (RN-H08, RN-H09): campos padrão, campos declarados e o resumo, tudo já mascarado.</summary>
public sealed record HttpStepResult(string Summary, JsonObject Fields, string? Problem);

/// <summary>
/// Transforma a resposta no retorno da etapa. O corpo bruto só entra no retorno quando a etapa liga <c>StoreBody</c> ou quando
/// uma etapa seguinte o usa (<c>{etapas.chave.corpo...}</c>), porque a cascata lê o retorno guardado; sem isso o histórico fica
/// só com os campos declarados e um resumo de até 500 caracteres (RN-H09).
/// </summary>
public static class HttpStepResultBuilder
{
    public const int SummaryBodyMaxLength = 500;
    public const int StoredBodyMaxLength = 1_000_000;

    public static HttpStepResult Build(
        HttpRequestMessageSpec request, HttpResponseSnapshot response, StepHttp http, IReadOnlyList<ReturnField> declared,
        string stepKey, AutomationDocument definition, ISecretMasker masker)
    {
        var body = ParseBody(response, masker);
        var text = body is JsonValue v && v.TryGetValue<string>(out var s) ? s : body?.ToJsonString() ?? string.Empty;
        var snippet = text.Length <= SummaryBodyMaxLength ? text : text[..(SummaryBodyMaxLength - 1)].TrimEnd() + "…";
        var summary = $"{request.Method.ToString().ToUpperInvariant()} {SafeLocation(request.DisplayUrl)} → {response.Status}"
                      + (snippet.Length > 0 ? $". {snippet}" : ".");

        var headers = new JsonObject();
        foreach (var header in HttpHeaderPolicy.Display(response.Headers))
            headers[header.Name] = masker.Mask(header.Value);

        var fields = new JsonObject
        {
            ["status"] = response.Status,
            ["cabecalhos"] = headers,
            ["duracao_ms"] = response.DurationMs
        };

        string? problem = null;
        foreach (var field in declared)
        {
            if (body is not JsonObject root)
            {
                problem = "O corpo da resposta não é um objeto JSON, então os campos de retorno não puderam ser lidos (corpo).";
                break;
            }

            if (!root.TryGetPropertyValue(field.Name, out var value) || value is null)
            {
                problem = $"Falta o campo \"{field.Name}\" no corpo da resposta (corpo.{field.Name}).";
                break;
            }

            var wrong = StepResultContract.Check(field, value);
            if (wrong is not null)
            {
                problem = $"{wrong.TrimEnd('.')} (corpo.{field.Name}).";
                break;
            }

            fields[field.Name] = value.DeepClone();
        }

        if (http.StoreBody || IsBodyUsedLater(definition, stepKey))
        {
            if (text.Length > StoredBodyMaxLength)
            {
                fields["corpo"] = text[..StoredBodyMaxLength];
                fields["corpo_truncado"] = true;
            }
            else
            {
                fields["corpo"] = body?.DeepClone();
            }
        }

        // O retorno padrão mora junto dos campos: {etapas.x.conteudo} e {etapas.x.artefatos} funcionam como nas demais etapas.
        fields["conteudo"] = snippet;
        fields["artefatos"] = new JsonObject();

        return new HttpStepResult(summary, fields, problem);
    }

    /// <summary>JSON vira árvore; qualquer outro corpo vira texto. Todo texto sai mascarado.</summary>
    internal static JsonNode? ParseBody(HttpResponseSnapshot response, ISecretMasker masker)
    {
        var raw = response.Body;
        if (raw.Length == 0)
            return JsonValue.Create(string.Empty);

        var first = raw.AsSpan().TrimStart();
        var looksJson = (response.ContentType?.Contains("json", StringComparison.OrdinalIgnoreCase) ?? false)
                        || first.StartsWith("{") || first.StartsWith("[");
        if (looksJson)
        {
            try
            {
                return MaskStrings(JsonNode.Parse(raw), masker);
            }
            catch (JsonException)
            {
                // Não é JSON de verdade: vira texto.
            }
        }

        return JsonValue.Create(masker.Mask(raw));
    }

    private static JsonNode? MaskStrings(JsonNode? node, ISecretMasker masker)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                    Replace(obj[key], masker, masked => obj[key] = masked);
                return obj;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    var index = i;
                    Replace(array[i], masker, masked => array[index] = masked);
                }
                return array;
            case JsonValue value when value.TryGetValue<string>(out var text):
                return JsonValue.Create(masker.Mask(text));
            default:
                return node;
        }
    }

    // Objetos e listas são mascarados no lugar (um nó que já tem pai não pode ser atribuído de novo); só o texto é trocado.
    private static void Replace(JsonNode? child, ISecretMasker masker, Action<JsonNode?> assign)
    {
        if (child is JsonValue)
            assign(MaskStrings(child, masker));
        else
            MaskStrings(child, masker);
    }

    private static string SafeLocation(string displayUrl)
    {
        var query = displayUrl.IndexOf('?');
        return query < 0 ? displayUrl : displayUrl[..query];
    }

    /// <summary>Alguma outra etapa lê <c>{etapas.chave.corpo...}</c>.</summary>
    internal static bool IsBodyUsedLater(AutomationDocument definition, string stepKey)
    {
        var pattern = new Regex(@"\{etapas\." + Regex.Escape(stepKey) + @"\.corpo[.}]", RegexOptions.CultureInvariant);
        foreach (var step in definition.Steps ?? [])
        {
            if (step.Key == stepKey)
                continue;

            if (pattern.IsMatch(step.Instruction ?? string.Empty)
                || (step.Http is { } http && http.Texts().Any(pattern.IsMatch))
                || (step.Polling is { } polling && polling.Texts().Any(pattern.IsMatch))
                || (step.Callback is { } callback && callback.Texts().Any(pattern.IsMatch))
                || (step.Email?.Subject is { } subject && pattern.IsMatch(subject)))
                return true;
        }

        return false;
    }
}
