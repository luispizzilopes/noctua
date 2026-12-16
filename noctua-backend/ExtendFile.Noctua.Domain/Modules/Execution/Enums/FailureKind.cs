namespace ExtendFile.Noctua.Domain.Modules.Execution.Enums;

/// <summary>Natureza da falha de uma etapa: temporárias podem ter nova tentativa; as de configuração falham de imediato (RN-E06).</summary>
public enum FailureKind
{
    Temporary = 1,
    Configuration = 2,
    UsageLimit = 3,
    Interrupted = 4
}
