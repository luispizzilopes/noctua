namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>O que fazer com horários perdidos (RN-G05).</summary>
public enum MissedRunPolicy
{
    Ignore = 1,
    RunOnce = 2,
    RunAll = 3
}
