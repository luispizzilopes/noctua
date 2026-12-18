using System.Text.Json;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>Na edição a proposta é a mesma automação: uma só, com o mesmo nome (renomear não é feito pela conversa, RN-I10).</summary>
public static class AssistantEditRules
{
    public static string? Check(byte[] fileContent, string originalName)
    {
        using var document = JsonDocument.Parse(fileContent);
        if (!document.RootElement.TryGetProperty("automations", out var automations) || automations.ValueKind != JsonValueKind.Array)
            return "O arquivo precisa da lista \"automations\".";

        var names = automations.EnumerateArray()
            .Select(a => a.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString()?.Trim() : null)
            .ToList();

        return names.Count == 1 && string.Equals(names[0], originalName, StringComparison.OrdinalIgnoreCase)
            ? null
            : $"Esta conversa edita só a automação \"{originalName}\". O arquivo precisa ter uma única automação com exatamente esse nome; "
              + "se a pessoa pediu para renomear, explique em uma pergunta (kind question) que o nome é alterado no editor.";
    }
}
