using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

/// <summary>Tudo de que a instrução de uma etapa precisa além do próprio texto.</summary>
/// <param name="DefinedVariables">Nomes declarados na automação; usar um que não está aqui é erro de configuração.</param>
/// <param name="Secrets">Valores atuais dos segredos citados (já lidos do cofre).</param>
public sealed record RenderContext(
    IReadOnlyCollection<string> DefinedVariables,
    IReadOnlyDictionary<string, string> Variables,
    string? Item,
    IReadOnlyDictionary<string, StepOutput> PreviousOutputs,
    DateTime ExecutionLocalTime,
    IReadOnlyDictionary<string, string> Secrets,
    System.Text.Json.Nodes.JsonNode? InitialResponse = null,
    string? CallbackUrl = null,
    string? CallbackToken = null);

/// <summary>
/// Troca <c>{variavel}</c>, <c>{item}</c>, <c>{etapas.chave.campo}</c>, <c>{execucao.data|hora}</c> e <c>{segredos.NOME}</c>
/// numa passada só (um valor substituído nunca é lido de novo como marcador). Referência a algo que não existe é erro de
/// configuração, não texto em branco (RN-A03, RN-S02, RN-P10).
/// </summary>
public static partial class InstructionRenderer
{
    [GeneratedRegex(@"\{(?:(etapas)\.([a-z][a-z0-9_]*)(?:\.([a-z][a-z0-9_]*(?:\.[A-Za-z0-9_\-]+)*))?|(segredos)\.([A-Z][A-Z0-9_]*)|(execucao)\.(data|hora)|(origem)\.(resumo|estado|campos\.[a-z][a-z0-9_]*)|(tarefa)\.(titulo|resumo|conteudo|links)|(requisicao)\.(status|(?:cabecalhos|corpo)(?:\.[A-Za-z0-9_\-]+)*)|(callback)\.(url|token)|([a-z][a-z0-9_]*))\}")]
    private static partial Regex Pattern();

    public static ErrorOr<string> Render(string text, RenderContext context) => Render(text, context, escape: null);

    /// <param name="escape">Aplicada a cada valor que entra no texto (ex.: escapar HTML); o que não foi substituído fica como está.</param>
    /// <param name="rawFields">Campos "etapa.campo" que já são HTML e entram sem escape (só sanitizados).</param>
    public static ErrorOr<string> Render(
        string text, RenderContext context, Func<string, string>? escape, IReadOnlySet<string>? rawFields = null)
    {
        var errors = new List<Error>();

        var rendered = Pattern().Replace(text ?? string.Empty, match =>
        {
            var value = Resolve(match, context, errors);
            if (escape is null || value == match.Value)
                return value;

            return match.Groups[1].Success && rawFields?.Contains($"{match.Groups[2].Value}.{match.Groups[3].Value}") == true
                ? EmailHtmlSanitizer.Clean(value)
                : escape(value);
        });

        return errors.Count > 0 ? errors.DistinctBy(e => e.Description).ToList() : rendered;
    }

    private static string Resolve(Match match, RenderContext context, List<Error> errors)
    {
        if (match.Groups[1].Success)
            return StepValue(match.Groups[2].Value, match.Groups[3].Value, match.Value, context, errors);

        if (match.Groups[4].Success)
        {
            var name = match.Groups[5].Value;
            if (context.Secrets.TryGetValue(name, out var secret))
                return secret;

            errors.Add(Invalid($"O segredo \"{name}\" não existe no cofre."));
            return match.Value;
        }

        if (match.Groups[6].Success)
            return match.Groups[7].Value == "data"
                ? context.ExecutionLocalTime.ToString("yyyy-MM-dd")
                : context.ExecutionLocalTime.ToString("HH:mm");

        if (match.Groups[8].Success)
        {
            // Gatilho encadeado: o resultado da execução de origem chega como variáveis "origem.*" (RN-S11).
            var key = "origem." + match.Groups[9].Value;
            if (context.Variables.TryGetValue(key, out var origin))
                return origin;

            errors.Add(Invalid(context.Variables.ContainsKey("origem.estado")
                ? $"A execução de origem não retornou o campo \"{match.Groups[9].Value.Replace("campos.", "")}\" ({match.Value})."
                : $"{match.Value} só existe em execuções disparadas por um gatilho encadeado."));
            return match.Value;
        }

        if (match.Groups[10].Success)
        {
            // Disparada a partir de uma tarefa (RN-K11): o conteúdo dela chega como variáveis "tarefa.*".
            var key = "tarefa." + match.Groups[11].Value;
            if (context.Variables.TryGetValue(key, out var task))
                return task;

            errors.Add(Invalid($"{match.Value} só existe em execuções disparadas a partir de uma tarefa."));
            return match.Value;
        }

        if (match.Groups[12].Success)
            return InitialValue(match.Groups[13].Value, match.Value, context, errors);

        if (match.Groups[14].Success)
        {
            // {callback.url} e {callback.token} só existem na requisição inicial da etapa de callback (RN-H30).
            var marker = match.Groups[15].Value == "url" ? context.CallbackUrl : context.CallbackToken;
            if (marker is not null)
                return marker;

            errors.Add(Invalid($"{match.Value} só existe na requisição de uma etapa HTTP com callback."));
            return match.Value;
        }

        var variable = match.Groups[16].Value;
        if (variable == "item")
        {
            if (context.Item is not null)
                return context.Item;

            errors.Add(Invalid("A instrução usa {item}, mas esta etapa não está numa repetição."));
            return match.Value;
        }

        // Marcadores reservados sem a forma completa (ex.: "{etapas}") não são variáveis: ficam como texto.
        if (Defaults.ReservedPlaceholders.Contains(variable))
            return match.Value;

        if (!context.DefinedVariables.Contains(variable))
        {
            errors.Add(Invalid($"A variável \"{variable}\" não está definida na automação."));
            return match.Value;
        }

        if (context.Variables.TryGetValue(variable, out var value))
            return value;

        errors.Add(Invalid($"A variável \"{variable}\" não tem valor nesta execução."));
        return match.Value;
    }

    private static string StepValue(string stepKey, string field, string original, RenderContext context, List<Error> errors)
    {
        if (!context.PreviousOutputs.TryGetValue(stepKey, out var output))
        {
            errors.Add(Invalid($"A etapa \"{stepKey}\" ainda não tem resultado nesta execução ({original})."));
            return original;
        }

        if (field.Length == 0 || field == "resumo")
            return output.Summary;

        // "corpo.id" ou "corpo.itens.0.nome": o primeiro trecho é o campo; o resto desce pelo JSON (RN-H08).
        var path = field.Split('.');
        try
        {
            using var fields = JsonDocument.Parse(string.IsNullOrWhiteSpace(output.FieldsJson) ? "{}" : output.FieldsJson);
            if (fields.RootElement.TryGetProperty(path[0], out var value))
            {
                for (var i = 1; i < path.Length && value.ValueKind != JsonValueKind.Undefined; i++)
                    value = Descend(value, path[i]);

                if (value.ValueKind != JsonValueKind.Undefined)
                    return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
            }
        }
        catch (JsonException)
        {
            // Campos corrompidos: tratados como ausentes.
        }

        errors.Add(Invalid($"A etapa \"{stepKey}\" não retornou o campo \"{field}\" ({original})."));
        return original;
    }

    /// <summary><c>{requisicao.corpo.id}</c>: lê a resposta da requisição inicial da etapa de polling, válida só na consulta (RN-H17).</summary>
    private static string InitialValue(string path, string original, RenderContext context, List<Error> errors)
    {
        if (context.InitialResponse is null)
        {
            errors.Add(Invalid($"{original} só existe na consulta de uma etapa de polling que tem requisição inicial."));
            return original;
        }

        System.Text.Json.Nodes.JsonNode? current = context.InitialResponse;
        foreach (var segment in path.Split('.'))
        {
            current = current switch
            {
                System.Text.Json.Nodes.JsonObject obj => obj.FirstOrDefault(p => string.Equals(p.Key, segment, StringComparison.OrdinalIgnoreCase)).Value,
                System.Text.Json.Nodes.JsonArray array when int.TryParse(segment, out var index) && index >= 0 && index < array.Count => array[index],
                _ => null
            };

            if (current is null)
            {
                errors.Add(Invalid($"A resposta da requisição inicial não tem o campo \"{path}\" ({original})."));
                return original;
            }
        }

        return current is System.Text.Json.Nodes.JsonValue value && value.TryGetValue<string>(out var text) ? text : current.ToJsonString();
    }

    private static JsonElement Descend(JsonElement element, string segment)
    {
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(segment, out var property))
            return property;

        if (element.ValueKind == JsonValueKind.Array && int.TryParse(segment, out var index) && index >= 0 && index < element.GetArrayLength())
            return element[index];

        return default;
    }

    private static Error Invalid(string description) => Error.Validation("Step.Instruction", description);
}

/// <summary>Arquivos de contexto anexados ao fim da instrução (RN-S03). Total limitado a 100 KB.</summary>
public static class ContextAttachment
{
    public const int MaxBytes = 100 * 1024;

    public static string Append(string instruction, IReadOnlyList<(string Name, string Content)> files)
    {
        if (files.Count == 0)
            return instruction;

        var text = new StringBuilder(instruction).AppendLine().AppendLine().AppendLine("# Arquivos de contexto");
        foreach (var (name, content) in files)
            text.AppendLine().AppendLine($"## {name}").AppendLine("```").AppendLine(content).AppendLine("```");

        return text.ToString();
    }
}
