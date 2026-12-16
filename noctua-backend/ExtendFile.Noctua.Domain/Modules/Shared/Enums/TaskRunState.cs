namespace ExtendFile.Noctua.Domain.Modules.Shared.Enums;

/// <summary>Estado da execução que originou a tarefa (RN-K07). Tarefas manuais não têm estado.</summary>
public enum TaskRunState
{
    Running = 1,
    Succeeded = 2,
    Failed = 3,
    AwaitingApproval = 4,
    CompletedWithoutAction = 5,
    Cancelled = 6
}
