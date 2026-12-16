namespace ExtendFile.Noctua.Domain.Modules.Execution.Enums;

public enum StepRunState
{
    Running = 1,
    Succeeded = 2,
    NothingFound = 3,
    Failed = 4,
    Cancelled = 5,

    /// <summary>Saída copiada de uma execução anterior (RN-E08); o Claude não roda de novo.</summary>
    Reused = 6
}
