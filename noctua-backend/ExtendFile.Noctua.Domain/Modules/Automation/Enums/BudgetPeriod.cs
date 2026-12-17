namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>O período de um orçamento da automação (RN-L05).</summary>
public enum BudgetPeriod
{
    /// <summary>Máximo de execuções por dia, no fuso da automação.</summary>
    Daily = 1,

    /// <summary>Custo máximo por mês, no fuso da automação (só com chave de API).</summary>
    Monthly = 2
}
