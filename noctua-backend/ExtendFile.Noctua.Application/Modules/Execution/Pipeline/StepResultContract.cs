using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

/// <summary>O retorno de uma etapa já lido e conferido: status, resumo, conteúdo, artefatos e campos definidos (RN-S12).</summary>
public sealed record ParsedResult(
    string Status, string Summary, string Content, IReadOnlyList<string> Files, IReadOnlyList<string> Links, JsonObject Fields)
{
    public bool NothingFound => Status == StepResultContract.StatusNothingFound;
    public bool ReportedFailure => Status == StepResultContract.StatusFailed;
}

/// <summary>
/// O contrato de retorno: o pedido ao Claude (prompt de sistema) e a leitura do bloco <c>noctua-result</c> do texto final.
/// Os campos de retorno da etapa são exigidos; sem campos, a ausência do bloco não é erro e o texto vira o conteúdo.
/// </summary>
public static partial class StepResultContract
{
    public const int SummaryMaxLength = 280;
    public const string StatusSucceeded = "sucesso";
    public const string StatusNothingFound = "nada_encontrado";
    public const string StatusFailed = "falha";

    [GeneratedRegex(@"```noctua-result[ \t]*\r?\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex BlockPattern();

    public static string BuildSystemPrompt(IReadOnlyList<ReturnField> fields)
    {
        var text = new System.Text.StringBuilder();
        text.AppendLine("Ao terminar, encerre sua resposta com um bloco de código no formato abaixo, e nada depois dele:");
        text.AppendLine("```noctua-result");
        text.AppendLine("{\"status\": \"sucesso | nada_encontrado | falha\", \"resumo\": \"até 280 caracteres\", \"conteudo\": \"o resultado completo\",");
        text.AppendLine(" \"artefatos\": {\"arquivos\": [\"caminho relativo\"], \"links\": [\"https://...\"]}, \"campos\": { }}");
        text.AppendLine("```");

        if (fields.Count > 0)
        {
            text.AppendLine("Em \"campos\", devolva:");
            foreach (var field in fields)
                text.AppendLine($"- {field.Name} ({Describe(field)}){(field.Description is null ? "" : ": " + field.Description)}");

            // A instrução pode citar "@campo" para apontar para um destes campos; o texto dela não é alterado.
            text.AppendLine("Na instrução, \"@nome\" aponta para o campo \"nome\" acima.");
        }

        text.AppendLine("Use \"nada_encontrado\" quando não houver nada a fazer ou a relatar.");
        return text.ToString();
    }

    private static string Describe(ReturnField field) => field.Type switch
    {
        ReturnFieldType.Text => "texto",
        ReturnFieldType.Html => "texto com um documento HTML completo",
        ReturnFieldType.Number => field.Min is not null || field.Max is not null
            ? $"número de {field.Min?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-∞"} a {field.Max?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "∞"}"
            : "número",
        ReturnFieldType.Boolean => "verdadeiro ou falso",
        ReturnFieldType.TextList => "lista de textos",
        ReturnFieldType.ObjectList => "lista de objetos",
        _ => "texto"
    };

    /// <param name="fields">Campos esperados.</param>
    /// <param name="requireFields">Os campos foram definidos pelo usuário: ausência é erro.</param>
    /// <returns>O retorno lido, ou a lista de problemas (em português) para pedir a correção.</returns>
    public static (ParsedResult? Result, IReadOnlyList<string> Problems) Parse(
        string resultText, IReadOnlyList<ReturnField> fields, bool requireFields)
    {
        var matches = BlockPattern().Matches(resultText ?? string.Empty);
        if (matches.Count == 0)
        {
            var content = (resultText ?? string.Empty).Trim();
            return requireFields
                ? (null, ["Faltou o bloco ```noctua-result``` no fim da resposta."])
                : (new ParsedResult(StatusSucceeded, Truncate(content), content, [], [], new JsonObject()), []);
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(matches[^1].Groups[1].Value);
        }
        catch (JsonException exception)
        {
            return (null, [$"O bloco noctua-result não é um JSON válido: {exception.Message}"]);
        }

        if (root is not JsonObject json)
            return (null, ["O bloco noctua-result deve ser um objeto JSON."]);

        var problems = new List<string>();

        var status = json["status"]?.GetValueKind() == JsonValueKind.String ? json["status"]!.GetValue<string>() : StatusSucceeded;
        if (status is not (StatusSucceeded or StatusNothingFound or StatusFailed))
            problems.Add($"\"status\" deve ser sucesso, nada_encontrado ou falha (veio \"{status}\").");

        var content2 = AsText(json["conteudo"]);
        var summary = AsText(json["resumo"]);
        if (summary.Length == 0)
            summary = content2;

        var campos = json["campos"] as JsonObject ?? new JsonObject();
        var result = new JsonObject();
        foreach (var field in fields)
        {
            if (!campos.TryGetPropertyValue(field.Name, out var value) || value is null)
            {
                if (requireFields)
                    problems.Add($"Falta o campo \"{field.Name}\".");
                continue;
            }

            var problem = Check(field, value);
            if (problem is not null)
                problems.Add(problem);
            else
                result[field.Name] = value.DeepClone();
        }

        if (problems.Count > 0)
            return (null, problems);

        var artifacts = json["artefatos"] as JsonObject;
        return (new ParsedResult(
            status, Truncate(summary), content2, Strings(artifacts?["arquivos"]), Strings(artifacts?["links"]), result), []);
    }

    public static string Truncate(string summary)
    {
        var text = summary.Trim();
        return text.Length <= SummaryMaxLength ? text : text[..(SummaryMaxLength - 1)].TrimEnd() + "…";
    }

    public static string CorrectionMessage(IReadOnlyList<string> problems)
        => "O bloco noctua-result da sua resposta tem problemas:\n- " + string.Join("\n- ", problems)
           + "\nResponda apenas com o bloco noctua-result corrigido, sem refazer o trabalho.";

    /// <summary>Confere o valor contra o tipo e a faixa do campo; o problema em português, ou nulo se estiver certo.</summary>
    public static string? Check(ReturnField field, JsonNode value)
    {
        var kind = value.GetValueKind();
        switch (field.Type)
        {
            case ReturnFieldType.Text:
            case ReturnFieldType.Html:
                return kind == JsonValueKind.String ? null : $"O campo \"{field.Name}\" deve ser texto.";

            case ReturnFieldType.Boolean:
                return kind is JsonValueKind.True or JsonValueKind.False ? null : $"O campo \"{field.Name}\" deve ser verdadeiro ou falso.";

            case ReturnFieldType.Number:
                if (kind != JsonValueKind.Number)
                    return $"O campo \"{field.Name}\" deve ser um número.";
                var number = value.GetValue<double>();
                if ((field.Min is { } min && number < min) || (field.Max is { } max && number > max))
                    return $"O campo \"{field.Name}\" ({number}) está fora da faixa {field.Min?.ToString() ?? "-∞"} a {field.Max?.ToString() ?? "∞"}.";
                return null;

            case ReturnFieldType.TextList:
                return value is JsonArray texts && texts.All(i => i?.GetValueKind() == JsonValueKind.String)
                    ? null : $"O campo \"{field.Name}\" deve ser uma lista de textos.";

            case ReturnFieldType.ObjectList:
                return value is JsonArray objects && objects.All(i => i is JsonObject)
                    ? null : $"O campo \"{field.Name}\" deve ser uma lista de objetos.";

            default:
                return null;
        }
    }

    private static string AsText(JsonNode? node)
        => node is null ? string.Empty : node.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : node.ToJsonString();

    private static IReadOnlyList<string> Strings(JsonNode? node)
        => node is JsonArray array
            ? array.Where(i => i?.GetValueKind() == JsonValueKind.String).Select(i => i!.GetValue<string>()).Where(s => s.Length > 0).ToList()
            : [];
}
