using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

public partial class Automation
{
    /// <summary>Quantas perdas seguidas de um gatilho disparam o aviso (RN-G07).</summary>
    public const int MissesBeforeWarning = 3;

    /// <summary>
    /// Põe o relógio dos gatilhos agendados para andar a partir de agora: nada que "teria acontecido" antes da ativação (ou
    /// da criação do gatilho) conta como perdido. Devolve se mudou algo.
    /// </summary>
    public bool StartTriggerClocks(DateTime nowUtc, bool restart = false)
    {
        var changed = false;
        foreach (var trigger in _triggers.Where(t => t.Type is TriggerType.Interval or TriggerType.FixedTimes or TriggerType.OneTime or TriggerType.Cron))
        {
            if (!restart && trigger.LastEvaluatedAtUtc is not null)
                continue;

            trigger.StartClock(nowUtc);
            changed = true;
        }

        return changed;
    }

    /// <summary>
    /// Registra o resultado de um tick para o gatilho: até onde já se olhou, quantas execuções saíram, quantas ocorrências foram
    /// perdidas e se alguma disparou no horário. A terceira perda seguida emite o aviso; disparar no horário zera a contagem (RN-G07).
    /// A data única se desativa depois de passar (RN-G04).
    /// </summary>
    public ErrorOr<Success> RecordTriggerTick(
        Guid triggerId, DateTime evaluatedUntilUtc, int occurrences, int fired, int missed, bool firedOnTime, DateTime nowUtc)
    {
        var trigger = _triggers.FirstOrDefault(t => t.Id == triggerId);
        if (trigger is null)
            return AutomationErrors.NotFound;

        trigger.Record(evaluatedUntilUtc, fired, nowUtc);

        if (missed > 0)
        {
            var before = trigger.ConsecutiveMisses;
            trigger.SetMisses(before + missed);
            if (before < MissesBeforeWarning && trigger.ConsecutiveMisses >= MissesBeforeWarning)
                AddEvent(new MissedRunsDetected(Id, trigger.Id, trigger.ConsecutiveMisses));
        }

        if (firedOnTime)
            trigger.SetMisses(0);

        if (trigger.Type == TriggerType.OneTime && occurrences > 0)
            trigger.Disable();

        return Result.Success;
    }
}
