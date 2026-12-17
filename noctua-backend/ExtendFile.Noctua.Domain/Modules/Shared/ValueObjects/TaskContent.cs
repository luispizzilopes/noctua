using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.ValueObject;
using ExtendFile.Noctua.Domain.Modules.Shared.Constants;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

/// <summary>
/// Conteúdo de uma tarefa, igual para cartões e itens de TODO list (RN-K07): título, resumo, estado da execução,
/// etiquetas, data, artefatos e vínculo opcional com a execução e a automação de origem. Tarefas manuais
/// (RN-K12) não têm estado nem vínculos.
/// </summary>
public sealed class TaskContent : ValueObject
{
    public const int TitleMaxLength = 200;
    public const int SummaryMaxLength = 4000;
    public const int MaxLabels = 20;
    public const int LabelMaxLength = 50;
    public const int MaxArtifacts = 50;
    public const int ArtifactLabelMaxLength = 100;
    public const int ArtifactTargetMaxLength = 2000;
    public const int MaxRecurrences = 50;

    public string Title { get; private set; } = string.Empty;
    public string? Summary { get; private set; }
    public TaskRunState? RunState { get; private set; }
    public IReadOnlyList<string> Labels { get; private set; } = [];

    /// <summary>Data da tarefa (UTC), quando houver.</summary>
    public DateTime? DateUtc { get; private set; }
    public IReadOnlyList<TaskArtifact> Artifacts { get; private set; } = [];
    public Guid? RunId { get; private set; }
    public Guid? AutomationId { get; private set; }

    /// <summary>Quando a mesma tarefa foi encontrada de novo por outra execução (RN-K10), da mais antiga para a mais nova.</summary>
    public IReadOnlyList<TaskRecurrence> Recurrences { get; private set; } = [];

    private TaskContent() { }

    public static ErrorOr<TaskContent> Create(
        string title,
        string? summary,
        TaskRunState? runState,
        IEnumerable<string>? labels,
        DateTime? date,
        IEnumerable<TaskArtifact>? artifacts,
        Guid? runId,
        Guid? automationId,
        IEnumerable<TaskRecurrence>? recurrences = null)
    {
        var errors = new List<Error>();

        var trimmedTitle = title?.Trim() ?? string.Empty;
        if (trimmedTitle.Length is 0 or > TitleMaxLength)
            errors.Add(TaskContentErrors.TitleInvalid);

        var trimmedSummary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
        if (trimmedSummary is { Length: > SummaryMaxLength })
            errors.Add(TaskContentErrors.SummaryInvalid);

        if (runState is { } state && !Enum.IsDefined(state))
            errors.Add(TaskContentErrors.RunStateInvalid);

        var cleanLabels = (labels ?? [])
            .Select(label => label?.Trim() ?? string.Empty)
            .Where(label => label.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (cleanLabels.Count > MaxLabels || cleanLabels.Any(label => label.Length > LabelMaxLength))
            errors.Add(TaskContentErrors.LabelsInvalid);

        var cleanArtifacts = (artifacts ?? [])
            .Select(a => a with { Label = a.Label?.Trim() ?? string.Empty, Target = a.Target?.Trim() ?? string.Empty })
            .ToList();
        if (cleanArtifacts.Count > MaxArtifacts || cleanArtifacts.Any(IsInvalid))
            errors.Add(TaskContentErrors.ArtifactsInvalid);

        if (errors.Count > 0)
            return errors;

        return new TaskContent
        {
            Title = trimmedTitle,
            Summary = trimmedSummary,
            RunState = runState,
            Labels = cleanLabels,
            DateUtc = date is null ? null : ToUtc(date.Value),
            Artifacts = cleanArtifacts,
            RunId = runId,
            AutomationId = automationId,
            Recurrences = (recurrences ?? []).TakeLast(MaxRecurrences).ToList()
        };
    }

    /// <summary>Tarefa criada à mão (RN-K12): sem estado de execução nem vínculos.</summary>
    public static ErrorOr<TaskContent> CreateManual(
        string title, string? summary, IEnumerable<string>? labels, DateTime? date, IEnumerable<TaskArtifact>? artifacts)
        => Create(title, summary, null, labels, date, artifacts, null, null);

    /// <summary>Edição do usuário: troca o que ele enxerga e preserva o estado e os vínculos com a execução.</summary>
    public ErrorOr<TaskContent> Edit(
        string title, string? summary, IEnumerable<string>? labels, DateTime? date, IEnumerable<TaskArtifact>? artifacts)
        => Create(title, summary, RunState, labels, date, artifacts, RunId, AutomationId, Recurrences);

    private static bool IsInvalid(TaskArtifact artifact)
        => !Enum.IsDefined(artifact.Kind)
           || artifact.Label.Length > ArtifactLabelMaxLength
           || artifact.Target.Length is 0 or > ArtifactTargetMaxLength;

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Title;
        yield return Summary;
        yield return RunState;
        foreach (var label in Labels)
            yield return label;
        yield return DateUtc;
        foreach (var artifact in Artifacts)
            yield return artifact;
        yield return RunId;
        yield return AutomationId;
        foreach (var recurrence in Recurrences)
            yield return recurrence;
    }
}
