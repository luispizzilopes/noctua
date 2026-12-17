using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

public partial class Automation
{
    /// <summary>
    /// Registra que o orçamento do período foi atingido e emite o evento só na primeira vez de cada período (RN-L05): vários gatilhos
    /// no mesmo dia, depois do máximo, geram um único aviso. Devolve se o evento foi emitido.
    /// </summary>
    public bool RecordBudgetReached(BudgetPeriod period, string periodKey)
    {
        if (period == BudgetPeriod.Daily ? BudgetNotifiedDay == periodKey : BudgetNotifiedMonth == periodKey)
            return false;

        if (period == BudgetPeriod.Daily)
            BudgetNotifiedDay = periodKey;
        else
            BudgetNotifiedMonth = periodKey;

        AddEvent(new BudgetReached(Id, period, periodKey));
        return true;
    }
}
