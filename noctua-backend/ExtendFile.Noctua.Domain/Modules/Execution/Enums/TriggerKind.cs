namespace ExtendFile.Noctua.Domain.Modules.Execution.Enums;

/// <summary>O que originou a execução.</summary>
public enum TriggerKind
{
    Manual = 1,
    Schedule = 2,
    Chained = 3,
    Rerun = 4
}
