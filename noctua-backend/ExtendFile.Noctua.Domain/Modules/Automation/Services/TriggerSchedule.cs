using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>
/// As ocorrências de um gatilho já com a vigência aplicada (RN-G04): nada antes do início, depois do fim ou além do número
/// máximo de execuções, e nada num gatilho de data única que já disparou. Fuso: o do gatilho ou, sem ele, o da instância.
/// </summary>
public static class TriggerSchedule
{
    public static bool IsScheduled(Trigger trigger) => trigger.Type is TriggerType.Interval or TriggerType.FixedTimes or TriggerType.OneTime or TriggerType.Cron;

    public static TimeZoneInfo ZoneOf(Trigger trigger, TimeZoneInfo instanceZone)
    {
        if (!string.IsNullOrWhiteSpace(trigger.TimeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(trigger.TimeZoneId);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                // Cai para o fuso da instância.
            }
        }

        return instanceZone;
    }

    /// <summary>Ocorrências em (<paramref name="afterUtc"/>, <paramref name="untilUtc"/>], em ordem. Lazy: quem só quer algumas, só paga por elas.</summary>
    public static IEnumerable<DateTime> Between(Trigger trigger, TimeZoneInfo instanceZone, DateTime afterUtc, DateTime untilUtc)
    {
        if (trigger.Disabled || !IsScheduled(trigger))
            return [];

        var remaining = trigger.MaxRuns is { } max ? max - trigger.FireCount : int.MaxValue;
        if (remaining <= 0)
            return [];

        var anchor = trigger.StartsAtUtc ?? trigger.AnchorUtc ?? afterUtc;
        var occurrences = ScheduleCalculator.Occurrences(trigger.Schedule, ZoneOf(trigger, instanceZone), afterUtc, untilUtc, anchor)
            .Where(at => (trigger.StartsAtUtc is not { } start || at >= start) && (trigger.EndsAtUtc is not { } end || at <= end));

        return remaining == int.MaxValue ? occurrences : occurrences.Take(remaining);
    }
}
