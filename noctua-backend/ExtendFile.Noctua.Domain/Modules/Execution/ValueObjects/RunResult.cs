using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

public enum ResultArtifactKind
{
    File = 1,
    Link = 2,
    Branch = 3,
    PullRequest = 4
}

public sealed record ResultArtifact(ResultArtifactKind Kind, string Label, string Target, string StepKey, int? ItemIndex = null);

/// <summary>Uma passagem por uma etapa no resultado: o que fez, com que modelo, quanto durou e consumiu.</summary>
public sealed record ResultStep(
    string StepKey, int? ItemIndex, int Attempt, StepRunState State, string? Summary, string? Model, long DurationMs,
    StepUsage? Usage, string? Failure);

public sealed record ResultBlockedAction(string StepKey, string Tool, string? Target);

public sealed record ResultUnprocessedItem(string StepKey, int Index, string Value);

/// <summary>
/// O resultado final de uma execução (RN-E02): estado e motivo, resumo de cada etapa, artefatos, duração, modelos, consumo,
/// ações bloqueadas, itens não processados e as marcações "teste", "atrasada" e "sem restrições". Montado quando a execução
/// chega a estado final e guardado nela, para consulta sem reler o log.
/// </summary>
public sealed record RunResult(
    RunState State,
    string? Reason,
    bool IsTest,
    bool WasDelayed,
    bool Unrestricted,
    DateTime? StartedAtUtc,
    DateTime? FinishedAtUtc,
    long DurationMs,
    IReadOnlyList<ResultStep> Steps,
    IReadOnlyList<ResultArtifact> Artifacts,
    IReadOnlyList<string> Models,
    StepUsage? Usage,
    IReadOnlyList<ResultBlockedAction> BlockedActions,
    IReadOnlyList<ResultUnprocessedItem> UnprocessedItems,
    IReadOnlyList<string> Warnings);
