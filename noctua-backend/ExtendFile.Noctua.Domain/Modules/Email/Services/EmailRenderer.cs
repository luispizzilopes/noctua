using System.Text.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Email.Services;

/// <summary>Os dados de uma execução disponíveis para os marcadores de um e-mail.</summary>
/// <param name="State">O estado em português ("Concluída", "Falhou"...).</param>
/// <param name="Summary">O resumo da execução: o que cada etapa fez.</param>
/// <param name="Steps">O retorno mais recente de cada etapa, por chave.</param>
/// <param name="Item">Etapa dentro de uma repetição por item: o item atual (<c>{item}</c>).</param>
public sealed record EmailRenderContext(
    string AutomationName,
    Guid RunId,
    string State,
    string? Reason,
    string Summary,
    DateTime LocalTime,
    TimeSpan Duration,
    IReadOnlyDictionary<string, string> Variables,
    IReadOnlyDictionary<string, StepOutput> Steps,
    string? Item = null);

/// <summary>
/// Preenche os marcadores de um modelo de e-mail: <c>{automacao}</c>, <c>{item}</c> (dentro de repetições), <c>{execucao.estado|motivo|resumo|data|hora|duracao|id}</c>,
/// <c>{etapas.chave}</c> / <c>{etapas.chave.campo}</c> e <c>{variaveis.nome}</c>. Diferente da instrução de uma etapa, marcador
/// desconhecido ou sem valor fica como está (o e-mail sai depois da execução e não pode falhar por causa do texto), e nunca existe
/// <c>{segredos.NOME}</c>: segredo não vai para e-mail. Em HTML, os valores entram escapados.
/// </summary>
public static partial class EmailRenderer
{
    [GeneratedRegex(@"\{(?:(automacao|item)|execucao\.(estado|motivo|resumo|data|hora|duracao|id)|etapas\.([a-z][a-z0-9_]*)(?:\.([a-z][a-z0-9_]*))?|variaveis\.([a-z][a-z0-9_]*))\}")]
    private static partial Regex Pattern();

    /// <param name="rawHtmlFields">Campos "etapa.campo" do tipo HTML: em e-mail HTML entram sem escape (só sanitizados).</param>
    public static string Render(string text, EmailFormat format, EmailRenderContext context, IReadOnlySet<string>? rawHtmlFields = null)
        => Pattern().Replace(text ?? string.Empty, match =>
        {
            var value = ValueOf(match, context);
            if (value is null)
                return match.Value;

            return format == EmailFormat.Html && match.Groups[3].Success && match.Groups[4].Length > 0
                   && rawHtmlFields?.Contains($"{match.Groups[3].Value}.{match.Groups[4].Value}") == true
                ? EmailHtmlSanitizer.Clean(value)
                : Escape(value, format);
        });

    /// <summary>O assunto é sempre uma linha de texto: sem escape de HTML e sem quebras de linha.</summary>
    public static string RenderSubject(string text, EmailRenderContext context)
        => Pattern().Replace(text ?? string.Empty, match =>
            (ValueOf(match, context) ?? match.Value).ReplaceLineEndings(" ").Trim());

    private static string? ValueOf(Match match, EmailRenderContext context)
    {
        if (match.Groups[1].Success)
            return match.Groups[1].Value == "item" ? context.Item : context.AutomationName;

        if (match.Groups[2].Success)
            return match.Groups[2].Value switch
            {
                "estado" => context.State,
                "motivo" => context.Reason ?? string.Empty,
                "resumo" => context.Summary,
                "data" => context.LocalTime.ToString("dd/MM/yyyy"),
                "hora" => context.LocalTime.ToString("HH:mm"),
                "duracao" => FormatDuration(context.Duration),
                _ => context.RunId.ToString()
            };

        if (match.Groups[3].Success)
            return StepValue(match.Groups[3].Value, match.Groups[4].Value, context);

        return context.Variables.TryGetValue(match.Groups[5].Value, out var variable) ? variable : null;
    }

    private static string? StepValue(string stepKey, string field, EmailRenderContext context)
    {
        if (!context.Steps.TryGetValue(stepKey, out var output))
            return null;

        if (field.Length == 0 || field == "resumo")
            return output.Summary;

        try
        {
            using var fields = JsonDocument.Parse(string.IsNullOrWhiteSpace(output.FieldsJson) ? "{}" : output.FieldsJson);
            if (fields.RootElement.TryGetProperty(field, out var value))
                return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.GetRawText();
        }
        catch (JsonException)
        {
            // Campos corrompidos: tratados como ausentes.
        }

        return null;
    }

    /// <summary>Um valor a entrar no corpo: em HTML, escapado e com quebras de linha como <c>&lt;br&gt;</c>.</summary>
    public static string Escape(string value, EmailFormat format)
        => format == EmailFormat.Html
            ? EscapeHtml(value).ReplaceLineEndings("<br>")
            : value;

    // Só os caracteres que mudam o HTML: acentos seguem como estão (WebUtility.HtmlEncode os viraria em &#225;).
    private static string EscapeHtml(string value)
        => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

    private static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalSeconds < 1)
            return "menos de 1s";
        if (duration.TotalMinutes < 1)
            return $"{(int)duration.TotalSeconds}s";
        if (duration.TotalHours < 1)
            return $"{(int)duration.TotalMinutes}min {duration.Seconds}s";
        return $"{(int)duration.TotalHours}h {duration.Minutes}min";
    }
}
