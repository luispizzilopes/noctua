namespace ExtendFile.Noctua.Domain.Modules.Execution.Enums;

/// <summary>Estado de uma execução (máquina de estados do Motor de Execução). Os estados finais são imutáveis.</summary>
public enum RunState
{
    Scheduled = 1,
    Queued = 2,
    Running = 3,
    Waiting = 4,
    AwaitingApproval = 5,
    Completed = 6,
    CompletedWithoutAction = 7,
    CompletedWithFailures = 8,
    Failed = 9,
    Rejected = 10,
    Cancelled = 11,
    Expired = 12,
    Skipped = 13
}

public static class RunStateExtensions
{
    public static bool IsFinal(this RunState state) => state >= RunState.Completed;

    /// <summary>Estados em que a execução terminou depois de rodar (contam para a suspensão por falhas, RN-E07).</summary>
    public static bool CountsForFailureStreak(this RunState state)
        => state is RunState.Completed or RunState.CompletedWithoutAction or RunState.CompletedWithFailures or RunState.Failed;
}
