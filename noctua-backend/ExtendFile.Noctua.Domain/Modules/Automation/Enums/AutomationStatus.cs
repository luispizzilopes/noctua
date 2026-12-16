namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Estado da automação (RN-A: tabela de estados). Só Ativa dispara gatilhos.</summary>
public enum AutomationStatus
{
    Draft = 1,
    Active = 2,
    Paused = 3,
    Suspended = 4,
    Archived = 5
}
