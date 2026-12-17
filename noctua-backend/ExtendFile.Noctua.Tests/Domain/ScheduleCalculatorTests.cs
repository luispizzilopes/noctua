using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Cálculo das ocorrências (RN-G01, RN-G02): tipos, fuso e horário de verão, sem I/O.</summary>
public class ScheduleCalculatorTests
{
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static readonly TimeZoneInfo Lisbon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

    private static DateTime U(int y, int m, int d, int h = 0, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

    private static List<DateTime> Run(Schedule schedule, TimeZoneInfo zone, DateTime after, DateTime until, DateTime? anchor = null)
        => ScheduleCalculator.Occurrences(schedule, zone, after, until, anchor ?? after).ToList();

    private static Schedule Fixed(string[] times, DayOfWeek[]? days = null, int[]? monthDays = null)
        => new(TriggerType.FixedTimes, Times: times, DaysOfWeek: days, DaysOfMonth: monthDays);

    // ---------- horários fixos

    [Fact]
    public void Fixed_times_fire_every_day_in_order_and_the_range_is_open_at_the_start_and_closed_at_the_end()
    {
        var occurrences = Run(Fixed(["01:00", "13:00"]), Utc, U(2026, 12, 16, 1), U(2026, 12, 17, 13));

        Assert.Equal([U(2026, 12, 16, 13), U(2026, 12, 17, 1), U(2026, 12, 17, 13)], occurrences);
    }

    [Fact]
    public void Fixed_times_are_read_in_the_given_zone()
    {
        var occurrences = Run(Fixed(["01:00"]), SaoPaulo, U(2026, 1, 10), U(2026, 1, 12));

        Assert.Equal([U(2026, 1, 10, 4), U(2026, 1, 11, 4)], occurrences);   // UTC-3 em 2026
    }

    [Fact]
    public void Fixed_times_on_weekdays_skip_the_other_days()
    {
        var occurrences = Run(Fixed(["09:00"], days: [DayOfWeek.Monday, DayOfWeek.Wednesday]), Utc, U(2026, 12, 13), U(2026, 12, 22));

        Assert.Equal([U(2026, 12, 14, 9), U(2026, 12, 16, 9), U(2026, 12, 21, 9)], occurrences);
    }

    [Fact]
    public void Fixed_times_on_month_days_skip_months_without_that_day()
    {
        var occurrences = Run(Fixed(["08:00"], monthDays: [31]), Utc, U(2026, 1, 1), U(2026, 5, 1));

        Assert.Equal([U(2026, 1, 31, 8), U(2026, 3, 31, 8)], occurrences);
    }

    // ---------- horário de verão (RN-G01)

    [Fact]
    public void A_nonexistent_time_in_Lisbon_moves_to_the_start_of_the_valid_hour()
    {
        var occurrences = Run(Fixed(["01:30"]), Lisbon, U(2026, 3, 29, 0), U(2026, 3, 29, 23));

        Assert.Equal([U(2026, 3, 29, 1, 0)], occurrences);   // 02:00 locais (UTC+1)
    }

    [Fact]
    public void A_repeated_local_time_in_Lisbon_runs_only_once_at_the_first_passage()
    {
        // 2026-10-25: às 02:00 o relógio volta para 01:00; 01:30 acontece duas vezes.
        var occurrences = Run(Fixed(["01:30"]), Lisbon, U(2026, 10, 25, 0), U(2026, 10, 25, 23));

        Assert.Equal([U(2026, 10, 25, 0, 30)], occurrences);   // a primeira passagem, ainda no horário de verão (UTC+1)
    }

    [Fact]
    public void The_historical_Sao_Paulo_gap_of_2018_moves_00_30_to_01_00()
    {
        // 2018-11-04: à 00:00 o relógio foi para 01:00 (horário de verão brasileiro, depois extinto).
        var occurrences = Run(Fixed(["00:30"]), SaoPaulo, U(2018, 11, 4, 0), U(2018, 11, 4, 12));

        Assert.Equal([U(2018, 11, 4, 3, 0)], occurrences);   // 01:00 locais, UTC-2
    }

    [Fact]
    public void The_historical_Sao_Paulo_repetition_of_2019_runs_once()
    {
        // 2019-02-17: à 00:00 o relógio voltou para 23:00 do dia 16; 23:30 do dia 16 aconteceu duas vezes.
        var occurrences = Run(Fixed(["23:30"]), SaoPaulo, U(2019, 2, 16, 12), U(2019, 2, 17, 12));

        Assert.Equal([U(2019, 2, 17, 1, 30)], occurrences);   // a primeira passagem (UTC-2)
    }

    [Fact]
    public void Times_on_ordinary_days_around_a_transition_are_unaffected()
    {
        var occurrences = Run(Fixed(["10:00"]), Lisbon, U(2026, 3, 28), U(2026, 3, 31));

        Assert.Equal([U(2026, 3, 28, 10), U(2026, 3, 29, 9), U(2026, 3, 30, 9)], occurrences);
    }

    // ---------- intervalo

    [Fact]
    public void An_interval_counts_from_the_anchor()
    {
        var schedule = new Schedule(TriggerType.Interval, EveryMinutes: 30);

        var occurrences = Run(schedule, Utc, U(2026, 12, 16, 1, 10), U(2026, 12, 16, 2, 40), anchor: U(2026, 12, 16, 1, 0));

        Assert.Equal([U(2026, 12, 16, 1, 30), U(2026, 12, 16, 2, 0), U(2026, 12, 16, 2, 30)], occurrences);
    }

    [Fact]
    public void An_interval_is_independent_of_where_the_range_starts()
    {
        var schedule = new Schedule(TriggerType.Interval, EveryMinutes: 45);
        var anchor = U(2026, 12, 16, 0, 0);

        var whole = Run(schedule, Utc, anchor, U(2026, 12, 16, 12), anchor);
        var tail = Run(schedule, Utc, U(2026, 12, 16, 5, 10), U(2026, 12, 16, 12), anchor);

        Assert.Equal(whole.Where(o => o > U(2026, 12, 16, 5, 10)), tail);
    }

    [Fact]
    public void An_interval_filtered_by_weekdays_skips_the_other_days()
    {
        var schedule = new Schedule(TriggerType.Interval, EveryMinutes: 720, DaysOfWeek: [DayOfWeek.Monday]);

        var occurrences = Run(schedule, Utc, U(2026, 12, 13), U(2026, 12, 20), anchor: U(2026, 12, 13));

        Assert.Equal([U(2026, 12, 14, 0), U(2026, 12, 14, 12)], occurrences);
    }

    [Fact]
    public void An_interval_with_a_daily_window_restarts_at_the_window_start_on_weekdays_only()
    {
        var schedule = new Schedule(TriggerType.Interval, EveryMinutes: 120, WindowStart: "08:00", WindowEnd: "20:00",
            DaysOfWeek: [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday]);

        var monday = Run(schedule, Utc, U(2026, 12, 14, 0), U(2026, 12, 15, 0));
        var saturday = Run(schedule, Utc, U(2026, 12, 19, 0), U(2026, 12, 20, 0));

        Assert.Equal([8, 10, 12, 14, 16, 18, 20], monday.Select(o => o.Hour));
        Assert.Empty(saturday);
    }

    [Fact]
    public void A_window_that_crosses_midnight_belongs_to_the_day_it_starts()
    {
        var schedule = new Schedule(TriggerType.Interval, EveryMinutes: 60, WindowStart: "22:00", WindowEnd: "02:00", DaysOfWeek: [DayOfWeek.Friday]);

        var occurrences = Run(schedule, Utc, U(2026, 12, 18, 0), U(2026, 12, 21, 0));

        Assert.Equal([U(2026, 12, 18, 22), U(2026, 12, 18, 23), U(2026, 12, 19, 0), U(2026, 12, 19, 1), U(2026, 12, 19, 2)], occurrences);
    }

    [Fact]
    public void A_daily_interval_keeps_the_local_time_across_a_daylight_saving_change()
    {
        var schedule = new Schedule(TriggerType.Interval, EveryMinutes: 1440);
        var anchor = U(2026, 3, 27, 10);   // 10:00 em Lisboa (UTC+0)

        var occurrences = Run(schedule, Lisbon, U(2026, 3, 27, 11), U(2026, 3, 31, 0), anchor);

        Assert.Equal([U(2026, 3, 28, 10), U(2026, 3, 29, 9), U(2026, 3, 30, 9)], occurrences);
    }

    // ---------- data única e cron

    [Fact]
    public void A_one_time_trigger_yields_its_instant_only_when_inside_the_range()
    {
        var schedule = new Schedule(TriggerType.OneTime, RunAtUtc: U(2026, 12, 20, 3));

        Assert.Equal([U(2026, 12, 20, 3)], Run(schedule, Utc, U(2026, 12, 19), U(2026, 12, 21)));
        Assert.Empty(Run(schedule, Utc, U(2026, 12, 20, 3), U(2026, 12, 21)));
        Assert.Empty(Run(schedule, Utc, U(2026, 12, 19), U(2026, 12, 20, 2)));
    }

    [Fact]
    public void Cron_runs_in_the_zone_of_the_trigger()
    {
        var schedule = new Schedule(TriggerType.Cron, CronExpression: "0 7 * * *");

        var occurrences = Run(schedule, SaoPaulo, U(2026, 12, 16, 0), U(2026, 12, 18, 0));

        Assert.Equal([U(2026, 12, 16, 10), U(2026, 12, 17, 10)], occurrences);
    }

    [Fact]
    public void Cron_steps_and_lists_work()
    {
        var schedule = new Schedule(TriggerType.Cron, CronExpression: "*/20 9-10 * * MON-FRI");

        var occurrences = Run(schedule, Utc, U(2026, 12, 18, 0), U(2026, 12, 19, 0));   // sexta

        Assert.Equal([U(2026, 12, 18, 9, 0), U(2026, 12, 18, 9, 20), U(2026, 12, 18, 9, 40), U(2026, 12, 18, 10, 0), U(2026, 12, 18, 10, 20), U(2026, 12, 18, 10, 40)], occurrences);
    }

    [Fact]
    public void Cron_for_the_first_monday_of_each_month_at_07_00()
    {
        const string expression = "0 7 1-7 * MON";
        Assert.True(ExtendFile.Noctua.Domain.Modules.Automation.Services.CronExpression.IsValid(expression));

        var occurrences = Run(new Schedule(TriggerType.Cron, CronExpression: expression), Utc, U(2026, 12, 1), U(2027, 3, 1));

        Assert.Equal([U(2026, 12, 7, 7), U(2027, 1, 4, 7), U(2027, 2, 1, 7)], occurrences);
    }

    [Fact]
    public void Cron_follows_the_daylight_saving_rules_too()
    {
        var gap = Run(new Schedule(TriggerType.Cron, CronExpression: "30 1 * * *"), Lisbon, U(2026, 3, 29, 0), U(2026, 3, 29, 23));
        var repeated = Run(new Schedule(TriggerType.Cron, CronExpression: "30 1 * * *"), Lisbon, U(2026, 10, 25, 0), U(2026, 10, 25, 23));

        Assert.Single(gap);
        Assert.Single(repeated);
        Assert.Equal(U(2026, 10, 25, 0, 30), repeated[0]);
    }

    [Fact]
    public void Manual_and_chained_triggers_have_no_occurrences()
    {
        Assert.Empty(Run(new Schedule(TriggerType.Manual), Utc, U(2026, 1, 1), U(2027, 1, 1)));
        Assert.Empty(Run(new Schedule(TriggerType.Chained, SourceAutomationId: Guid.NewGuid()), Utc, U(2026, 1, 1), U(2027, 1, 1)));
    }

    [Fact]
    public void An_empty_or_inverted_range_yields_nothing()
        => Assert.Empty(Run(Fixed(["01:00"]), Utc, U(2026, 12, 17), U(2026, 12, 16)));
}
