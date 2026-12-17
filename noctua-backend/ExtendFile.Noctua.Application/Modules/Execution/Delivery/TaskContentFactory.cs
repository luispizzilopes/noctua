using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Delivery;

/// <summary>Textos e artefatos que as estratégias montam a partir do resultado da execução (RN-K07).</summary>
public static class TaskContentFactory
{
    public static IReadOnlyList<TaskArtifact> ArtifactsOf(IEnumerable<ResultArtifact> artifacts)
        => artifacts.Select(a => new TaskArtifact(
                a.Kind switch
                {
                    ResultArtifactKind.File => TaskArtifactKind.File,
                    ResultArtifactKind.PullRequest => TaskArtifactKind.PullRequest,
                    _ => TaskArtifactKind.Link
                },
                Truncate(a.Label, TaskContent.ArtifactLabelMaxLength), Truncate(a.Target, TaskContent.ArtifactTargetMaxLength)))
            .DistinctBy(a => (a.Kind, a.Target)).Take(TaskContent.MaxArtifacts).ToList();

    /// <summary>O resumo de cada etapa já concluída, mais bloqueios, falhas e o motivo do estado final.</summary>
    public static string SummaryOf(RunResult result, Func<string, string> stepName)
    {
        var lines = new List<string>();

        foreach (var step in result.Steps.Where(s => s.State is StepRunState.Succeeded or StepRunState.NothingFound && !string.IsNullOrWhiteSpace(s.Summary)))
            lines.Add($"• {stepName(step.StepKey)}{(step.ItemIndex is { } i ? $" (item {i + 1})" : "")}: {step.Summary}");

        foreach (var step in result.Steps.Where(s => s.State == StepRunState.Failed && s.Failure is not null).TakeLast(3))
            lines.Add($"✗ {stepName(step.StepKey)}: {step.Failure}");

        foreach (var blocked in result.BlockedActions)
            lines.Add($"⚠ Ação bloqueada em {stepName(blocked.StepKey)}: {blocked.Tool}{(blocked.Target is null ? "" : $" — {blocked.Target}")}");

        if (result.UnprocessedItems.Count > 0)
            lines.Add($"{result.UnprocessedItems.Count} item(ns) não processado(s): {string.Join(", ", result.UnprocessedItems.Select(i => i.Value).Take(5))}");

        if (!string.IsNullOrWhiteSpace(result.Reason))
            lines.Add(result.Reason!);

        foreach (var warning in result.Warnings)
            lines.Add($"! {warning}");

        return Truncate(string.Join('\n', lines), TaskContent.SummaryMaxLength);
    }

    /// <summary>Título de uma tarefa por item: o campo de nome do objeto, ou o próprio texto.</summary>
    public static string ItemTitle(string value)
    {
        var text = value.Trim();
        if (text.StartsWith('{'))
        {
            try
            {
                using var json = System.Text.Json.JsonDocument.Parse(text);
                foreach (var name in new[] { "titulo", "title", "nome", "name" })
                {
                    if (json.RootElement.TryGetProperty(name, out var found) && found.ValueKind == System.Text.Json.JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(found.GetString()))
                        return Truncate(found.GetString()!.Trim(), TaskContent.TitleMaxLength);
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Texto que só parece JSON: usa como está.
            }
        }

        return Truncate(text.Length == 0 ? "(item sem texto)" : text, TaskContent.TitleMaxLength);
    }

    public static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
