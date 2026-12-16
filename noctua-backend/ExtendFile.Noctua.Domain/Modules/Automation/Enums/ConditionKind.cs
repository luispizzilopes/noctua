namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Tipo de condição de uma ligação (RN-S05, RN-S15).</summary>
public enum ConditionKind
{
    Status = 1,
    Field = 2,
    NaturalLanguage = 3,
    Otherwise = 4
}
