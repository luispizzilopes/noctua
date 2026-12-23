using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;

/// <summary>Os caminhos gravados na conversa (chave → caminho) e a junção com os informados numa mensagem (RN-I04, RN-I12).</summary>
public static class ConversationPaths
{
    public static List<AssistantPathRequest> Read(AssistantConversation conversation)
    {
        try
        {
            return JsonSerializer.Deserialize<List<AssistantPathRequest>>(conversation.PathsJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string Write(IEnumerable<AssistantPathRequest> paths) => JsonSerializer.Serialize(paths);

    public static List<AssistantPathRequest> Merge(IReadOnlyList<AssistantPathRequest> current, IReadOnlyList<AssistantPathRequest>? added)
    {
        var merged = current.ToList();
        foreach (var path in added ?? [])
        {
            if (string.IsNullOrWhiteSpace(path.Key))
                continue;

            merged.RemoveAll(p => string.Equals(p.Key, path.Key.Trim(), StringComparison.OrdinalIgnoreCase));
            merged.Add(path with { Key = path.Key.Trim() });
        }

        return merged;
    }
}
