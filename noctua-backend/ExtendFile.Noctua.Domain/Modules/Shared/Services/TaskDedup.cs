using System.Globalization;
using System.Text;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Shared.Services;

/// <summary>
/// Chave de deduplicação de uma tarefa gerada por execução (RN-K10): o PR, senão a URL principal, senão o título normalizado
/// (sem acentos, caixa e espaços extras). Duas tarefas da mesma automação com a mesma chave são a mesma tarefa.
/// </summary>
public static class TaskDedup
{
    public static string KeyFor(string title, IEnumerable<TaskArtifact> artifacts)
    {
        var list = artifacts.ToList();

        var pullRequest = list.FirstOrDefault(a => a.Kind == TaskArtifactKind.PullRequest);
        if (pullRequest is not null)
            return "pr:" + NormalizeUrl(pullRequest.Target);

        var link = list.FirstOrDefault(a => a.Kind == TaskArtifactKind.Link && IsUrl(a.Target));
        if (link is not null)
            return "url:" + NormalizeUrl(link.Target);

        return "title:" + NormalizeTitle(title);
    }

    public static string NormalizeTitle(string title)
    {
        var decomposed = (title ?? string.Empty).Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder();
        foreach (var c in decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
            plain.Append(char.ToLowerInvariant(c));

        return string.Join(' ', plain.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string NormalizeUrl(string url) => url.Trim().ToLowerInvariant().TrimEnd('/');

    private static bool IsUrl(string target) => target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                                                 || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}
