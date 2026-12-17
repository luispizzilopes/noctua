using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using Cron = Cronos.CronExpression;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>
/// Serviço de domínio puro: as ocorrências de uma agenda num fuso (RN-G01). Intervalo e horários fixos são calculados aqui
/// sobre <see cref="TimeZoneInfo"/>; o cron usa o Cronos. Horário de verão: um horário local que não existe (adiantamento do
/// relógio) ocorre no primeiro instante válido seguinte; um horário local repetido (atraso do relógio) ocorre uma só vez, na
/// primeira passagem. Não olha vigência nem estado do gatilho (isso é de <see cref="TriggerSchedule"/>).
/// </summary>
public static class ScheduleCalculator
{
    private const int MinutesPerDay = 24 * 60;

    /// <summary>Ocorrências em (<paramref name="afterUtc"/>, <paramref name="untilUtc"/>], em UTC e em ordem.</summary>
    /// <param name="anchorUtc">Ponto de partida dos intervalos sem janela (a vigência ou o instante em que o gatilho passou a valer).</param>
    public static IEnumerable<DateTime> Occurrences(Schedule schedule, TimeZoneInfo zone, DateTime afterUtc, DateTime untilUtc, DateTime anchorUtc)
    {
        if (untilUtc <= afterUtc)
            return [];

        return schedule.Type switch
        {
            TriggerType.Interval => Interval(schedule, zone, afterUtc, untilUtc, anchorUtc),
            TriggerType.FixedTimes => FixedTimes(schedule, zone, afterUtc, untilUtc),
            TriggerType.OneTime => OneTime(schedule, afterUtc, untilUtc),
            TriggerType.Cron => CronOccurrences(schedule, zone, afterUtc, untilUtc),
            _ => []
        };
    }

    // ---------- tipos

    private static IEnumerable<DateTime> OneTime(Schedule schedule, DateTime afterUtc, DateTime untilUtc)
    {
        if (schedule.RunAtUtc is { } at && at > afterUtc && at <= untilUtc)
            yield return DateTime.SpecifyKind(at, DateTimeKind.Utc);
    }

    private static IEnumerable<DateTime> CronOccurrences(Schedule schedule, TimeZoneInfo zone, DateTime afterUtc, DateTime untilUtc)
    {
        if (!Cron.TryParse(schedule.CronExpression ?? string.Empty, Cronos.CronFormat.Standard, out var expression))
            return [];

        return expression.GetOccurrences(
            DateTime.SpecifyKind(afterUtc, DateTimeKind.Utc), DateTime.SpecifyKind(untilUtc, DateTimeKind.Utc), zone,
            fromInclusive: false, toInclusive: true);
    }

    private static IEnumerable<DateTime> FixedTimes(Schedule schedule, TimeZoneInfo zone, DateTime afterUtc, DateTime untilUtc)
    {
        var times = (schedule.Times ?? []).Select(t => ClockTime.TryParse(t, out var time) ? time : (TimeOnly?)null)
            .Where(t => t is not null).Select(t => t!.Value).Order().ToList();

        foreach (var day in LocalDays(zone, afterUtc, untilUtc))
        {
            if (!Matches(schedule, day))
                continue;

            foreach (var instant in times.Select(time => ToUtc(day + time.ToTimeSpan(), zone)).Order())
            {
                if (instant > afterUtc && instant <= untilUtc)
                    yield return instant;
            }
        }
    }

    private static IEnumerable<DateTime> Interval(Schedule schedule, TimeZoneInfo zone, DateTime afterUtc, DateTime untilUtc, DateTime anchorUtc)
    {
        if (schedule.EveryMinutes is not { } every || every < 1)
            yield break;

        var weekdays = schedule.DaysOfWeek ?? [];

        if (!string.IsNullOrWhiteSpace(schedule.WindowStart) && !string.IsNullOrWhiteSpace(schedule.WindowEnd)
            && ClockTime.TryParse(schedule.WindowStart, out var start) && ClockTime.TryParse(schedule.WindowEnd, out var end))
        {
            // Dentro de cada janela diária (que pode atravessar a meia-noite) a contagem recomeça no início dela.
            foreach (var day in LocalDays(zone, afterUtc, untilUtc))
            {
                if (weekdays.Count > 0 && !weekdays.Contains(day.DayOfWeek))
                    continue;

                var windowStart = ToUtc(day + start.ToTimeSpan(), zone);
                var windowEnd = ToUtc(day + end.ToTimeSpan() + (end <= start ? TimeSpan.FromDays(1) : TimeSpan.Zero), zone);

                for (var instant = windowStart; instant <= windowEnd; instant = instant.AddMinutes(every))
                {
                    if (instant > afterUtc && instant <= untilUtc)
                        yield return instant;
                }
            }

            yield break;
        }

        if (every % MinutesPerDay == 0)
        {
            // "A cada N dias" mantém o horário local da âncora mesmo atravessando o horário de verão.
            var anchorLocal = TimeZoneInfo.ConvertTimeFromUtc(anchorUtc, zone);
            var stepDays = every / MinutesPerDay;

            for (var k = 0; ; k++)
            {
                var instant = ToUtc(DateTime.SpecifyKind(anchorLocal.AddDays((double)k * stepDays), DateTimeKind.Unspecified), zone);
                if (instant > untilUtc)
                    yield break;
                if (instant > afterUtc && Allowed(weekdays, instant, zone))
                    yield return instant;
            }
        }

        // Intervalo em minutos ou horas: passos de tempo decorrido a partir da âncora, sem se importar com o relógio local.
        var elapsed = afterUtc - anchorUtc;
        var first = elapsed < TimeSpan.Zero ? 0 : (long)(elapsed.TotalMinutes / every) + 1;
        if (first > 0 && anchorUtc.AddMinutes((first - 1) * (double)every) > afterUtc)
            first--;

        for (var k = Math.Max(0, first); ; k++)
        {
            var instant = anchorUtc.AddMinutes(k * (double)every);
            if (instant > untilUtc)
                yield break;
            if (instant > afterUtc && Allowed(weekdays, instant, zone))
                yield return instant;
        }
    }

    // ---------- fuso e horário de verão

    /// <summary>Converte um horário local em UTC aplicando as regras de horário de verão da especificação.</summary>
    public static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        if (zone.IsInvalidTime(local))
            return FirstInstantAtOrAfter(local, zone);

        if (zone.IsAmbiguousTime(local))
            return DateTime.SpecifyKind(local - zone.GetAmbiguousTimeOffsets(local).Max(), DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    /// <summary>O primeiro instante cujo horário local já alcançou <paramref name="local"/> (o fim do "buraco" do adiantamento).</summary>
    private static DateTime FirstInstantAtOrAfter(DateTime local, TimeZoneInfo zone)
    {
        var low = DateTime.SpecifyKind(local.AddHours(-30), DateTimeKind.Utc);
        var high = DateTime.SpecifyKind(local.AddHours(30), DateTimeKind.Utc);

        while ((high - low).TotalMinutes > 1)
        {
            var middle = low.AddMinutes(Math.Floor((high - low).TotalMinutes / 2));
            if (TimeZoneInfo.ConvertTimeFromUtc(middle, zone) >= local)
                high = middle;
            else
                low = middle;
        }

        return high;
    }

    /// <summary>Os dias locais (à meia-noite) que podem conter ocorrências no período, com folga de um dia para cada lado.</summary>
    private static IEnumerable<DateTime> LocalDays(TimeZoneInfo zone, DateTime afterUtc, DateTime untilUtc)
    {
        var first = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(afterUtc, DateTimeKind.Utc), zone).Date.AddDays(-1);
        var last = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(untilUtc, DateTimeKind.Utc), zone).Date.AddDays(1);

        for (var day = first; day <= last; day = day.AddDays(1))
            yield return DateTime.SpecifyKind(day, DateTimeKind.Unspecified);
    }

    private static bool Matches(Schedule schedule, DateTime day)
    {
        if (schedule.DaysOfMonth is { Count: > 0 } monthDays)
            return monthDays.Contains(day.Day);

        return schedule.DaysOfWeek is not { Count: > 0 } weekdays || weekdays.Contains(day.DayOfWeek);
    }

    private static bool Allowed(IReadOnlyList<DayOfWeek> weekdays, DateTime instantUtc, TimeZoneInfo zone)
        => weekdays.Count == 0 || weekdays.Contains(TimeZoneInfo.ConvertTimeFromUtc(instantUtc, zone).DayOfWeek);
}
