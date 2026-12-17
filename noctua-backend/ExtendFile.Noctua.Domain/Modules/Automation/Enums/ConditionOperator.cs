namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Operador de condição sobre um campo do retorno.</summary>
public enum ConditionOperator
{
    Equals = 1,
    NotEquals = 2,
    GreaterThan = 3,
    GreaterThanOrEqual = 4,
    LessThan = 5,
    LessThanOrEqual = 6,
    Contains = 7,
    IsEmpty = 8,
    IsNotEmpty = 9
}
