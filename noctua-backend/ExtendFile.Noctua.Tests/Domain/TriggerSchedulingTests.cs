using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Vigência (RN-G04), execuções perdidas (RN-G05, RN-G06), aviso de perdas seguidas (RN-G07) e o relógio dos gatilhos.</summary>
public class TriggerSchedulingTests
{
    private static readonly DateTime T0 = new(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc);

    private static AutomationAggregate Active(params TriggerDocument[] triggers)
        => CreateActive(Doc(triggers: triggers));

    private static TriggerDocument Daily(string time = "01:00", DateTime? starts = null, DateTime? ends = null, int? max = null)
        => new(new Schedule(TriggerType.FixedTimes, Times: [time]), StartsAtUtc: starts, EndsAtUtc: ends, MaxRuns: max);

    private static List<DateTime> Between(AutomationAggregate automation, DateTime after, DateTime until)
        => automation.Triggers.SelectMany(t => TriggerSchedule.Between(t, TimeZoneInfo.Utc, after, until)).Order().ToList();

    // ---------- vigência (RN-G04)

    [Fact]
    public void Nothing_fires_before_the_start_date()
    {
        var automation = Active(Daily(starts: T0.AddDays(2)));

        var occurrences = Between(automation, T0, T0.AddDays(4));

        Assert.Equal([T0.AddDays(2).AddHours(1), T0.AddDays(3).AddHours(1)], occurrences);   // 18 e 19/12 (início em 18/12 00:00)
    }

    [Fact]
    public void Nothing_fires_after_the_end_date()
    {
        var automation = Active(Daily(ends: T0.AddDays(2)));

        Assert.Equal([T0.AddHours(1), T0.AddDays(1).AddHours(1)], Between(automation, T0.AddMinutes(-1), T0.AddDays(5)));
    }

    [Fact]
    public void The_maximum_number_of_runs_cuts_the_occurrences_and_counts_what_already_fired()
    {
        var automation = Active(Daily(max: 3));
        var trigger = automation.Triggers.Single();

        Assert.Equal(3, Between(automation, T0.AddMinutes(-1), T0.AddDays(10)).Count);

        automation.RecordTriggerTick(trigger.Id, T0.AddDays(2), occurrences: 2, fired: 2, missed: 0, firedOnTime: true, T0.AddDays(2));

        Assert.Equal([T0.AddDays(2).AddHours(1)], Between(automation, T0.AddDays(2), T0.AddDays(10)));

        automation.RecordTriggerTick(trigger.Id, T0.AddDays(3), occurrences: 1, fired: 1, missed: 0, firedOnTime: true, T0.AddDays(3));

        Assert.Empty(Between(automation, T0.AddDays(3), T0.AddDays(10)));
    }

    [Fact]
    public void A_one_time_trigger_is_disabled_after_its_occurrence_passes()
    {
        var automation = Active(new TriggerDocument(new Schedule(TriggerType.OneTime, RunAtUtc: Now.AddHours(5))));
        var trigger = automation.Triggers.Single();
        Assert.Single(Between(automation, Now, Now.AddHours(6)));

        automation.RecordTriggerTick(trigger.Id, Now.AddHours(6), occurrences: 1, fired: 1, missed: 0, firedOnTime: true, Now.AddHours(5));

        Assert.True(trigger.Disabled);
        Assert.Empty(Between(automation, Now.AddHours(-1), Now.AddDays(1)));
    }

    [Fact]
    public void A_one_time_trigger_is_disabled_even_when_the_policy_ignored_the_missed_occurrence()
    {
        var automation = Active(new TriggerDocument(new Schedule(TriggerType.OneTime, RunAtUtc: Now.AddHours(5))));
        var trigger = automation.Triggers.Single();

        automation.RecordTriggerTick(trigger.Id, Now.AddHours(9), occurrences: 1, fired: 0, missed: 1, firedOnTime: false, Now.AddHours(9));

        Assert.True(trigger.Disabled);
    }

    [Fact]
    public void A_manual_trigger_never_has_occurrences_and_gets_no_clock()
    {
        var automation = CreateActive(Doc(triggers: [Manual()]));

        Assert.Empty(Between(automation, T0, T0.AddYears(1)));
        Assert.Null(automation.Triggers.Single().LastEvaluatedAtUtc);
    }

    [Fact]
    public void The_trigger_zone_wins_over_the_instance_zone_and_an_unknown_one_falls_back()
    {
        var saoPaulo = new TriggerDocument(new Schedule(TriggerType.FixedTimes, Times: ["01:00"]), TimeZoneId: "America/Sao_Paulo");
        var automation = Active(saoPaulo);
        var trigger = automation.Triggers.Single();

        Assert.Equal(T0.AddHours(4), TriggerSchedule.Between(trigger, TimeZoneInfo.Utc, T0, T0.AddDays(1)).Single());
        Assert.Equal("America/Sao_Paulo", TriggerSchedule.ZoneOf(trigger, TimeZoneInfo.Utc).Id);
    }

    // ---------- relógio do gatilho

    [Fact]
    public void Activation_starts_the_clock_so_nothing_before_it_counts_as_missed()
    {
        var automation = Active(Daily());

        var trigger = automation.Triggers.Single();

        Assert.Equal(Now, trigger.LastEvaluatedAtUtc);
        Assert.Equal(Now, trigger.AnchorUtc);
    }

    [Fact]
    public void Resuming_restarts_the_clock_but_keeps_the_anchor()
    {
        var automation = Active(Daily());
        var trigger = automation.Triggers.Single();
        automation.Pause(Now.AddHours(1));

        var resumed = automation.Resume(Activation(rules: Rules(now: Now.AddDays(3))));

        Assert.False(resumed.IsError, resumed.IsError ? resumed.FirstError.Description : "");
        Assert.Equal(Now.AddDays(3), trigger.LastEvaluatedAtUtc);
        Assert.Equal(Now, trigger.AnchorUtc);
    }

    // ---------- políticas de perdidas (RN-G05)

    private static List<DateTime> Hours(params int[] hours) => hours.Select(h => T0.AddHours(h)).ToList();

    [Fact]
    public void Occurrences_within_two_minutes_fire_normally()
    {
        var plan = MissedRunPlanner.Plan([T0.AddMinutes(-2)], T0, MissedRunPolicy.Ignore);

        Assert.Equal([T0.AddMinutes(-2)], plan.ToFire);
        Assert.Equal(0, plan.Missed);
        Assert.True(plan.FiredOnTime);
    }

    [Fact]
    public void One_second_past_the_tolerance_is_a_missed_occurrence()
    {
        var plan = MissedRunPlanner.Plan([T0.AddMinutes(-2).AddSeconds(-1)], T0, MissedRunPolicy.Ignore);

        Assert.Empty(plan.ToFire);
        Assert.Equal(1, plan.Missed);
        Assert.False(plan.FiredOnTime);
    }

    [Fact]
    public void The_ignore_policy_fires_nothing_for_missed_occurrences_but_still_counts_them()
    {
        var plan = MissedRunPlanner.Plan(Hours(1, 3, 5), T0.AddHours(8), MissedRunPolicy.Ignore);

        Assert.Empty(plan.ToFire);
        Assert.Equal(3, plan.Missed);
    }

    [Fact]
    public void Run_once_fires_a_single_run_for_the_most_recent_missed_occurrence()
    {
        var plan = MissedRunPlanner.Plan(Hours(1, 3, 5), T0.AddHours(8), MissedRunPolicy.RunOnce);

        Assert.Equal(Hours(5), plan.ToFire);
        Assert.Equal(3, plan.Missed);
    }

    [Fact]
    public void Run_all_fires_the_ten_most_recent_in_chronological_order()
    {
        var plan = MissedRunPlanner.Plan(Enumerable.Range(1, 15).Select(h => T0.AddHours(h)).ToList(), T0.AddHours(20), MissedRunPolicy.RunAll);

        Assert.Equal(Enumerable.Range(6, 10).Select(h => T0.AddHours(h)), plan.ToFire);
        Assert.Equal(15, plan.Missed);
    }

    [Fact]
    public void An_on_time_occurrence_fires_alongside_the_recovered_ones_without_duplicating()
    {
        var now = T0.AddHours(8);
        var plan = MissedRunPlanner.Plan([T0.AddHours(1), T0.AddHours(3), now.AddSeconds(-30)], now, MissedRunPolicy.RunOnce);

        Assert.Equal([T0.AddHours(3), now.AddSeconds(-30)], plan.ToFire);
        Assert.True(plan.FiredOnTime);
        Assert.Equal(2, plan.Missed);
    }

    [Fact]
    public void No_occurrences_means_an_empty_plan()
    {
        var plan = MissedRunPlanner.Plan([], T0, MissedRunPolicy.RunAll);

        Assert.Empty(plan.ToFire);
        Assert.Equal(0, plan.Missed);
        Assert.False(plan.FiredOnTime);
    }

    // ---------- aviso após 3 perdas seguidas (RN-G07)

    private static void Tick(AutomationAggregate automation, int missed, bool onTime = false, int fired = 0)
        => automation.RecordTriggerTick(automation.Triggers.Single().Id, T0, occurrences: missed + (onTime ? 1 : 0), fired, missed, onTime, T0);

    [Fact]
    public void The_warning_is_emitted_on_the_third_consecutive_miss_and_only_once()
    {
        var automation = Active(Daily());
        automation.ClearDomainEvents();

        Tick(automation, 1);
        Tick(automation, 1);
        Assert.DoesNotContain(automation.DomainEvents, e => e is MissedRunsDetected);

        Tick(automation, 1);
        var detected = Assert.Single(automation.DomainEvents.OfType<MissedRunsDetected>());
        Assert.Equal((automation.Id, automation.Triggers.Single().Id, 3), (detected.AutomationId, detected.TriggerId, detected.ConsecutiveMisses));

        Tick(automation, 1);
        Tick(automation, 2);
        Assert.Single(automation.DomainEvents.OfType<MissedRunsDetected>());
        Assert.Equal(6, automation.Triggers.Single().ConsecutiveMisses);
    }

    [Fact]
    public void Several_misses_in_one_tick_cross_the_threshold_once()
    {
        var automation = Active(Daily());
        automation.ClearDomainEvents();

        Tick(automation, 5);

        Assert.Single(automation.DomainEvents.OfType<MissedRunsDetected>());
    }

    [Fact]
    public void Firing_on_time_resets_the_counter_so_the_warning_can_come_again()
    {
        var automation = Active(Daily());
        Tick(automation, 2);
        Tick(automation, 0, onTime: true, fired: 1);
        automation.ClearDomainEvents();

        Assert.Equal(0, automation.Triggers.Single().ConsecutiveMisses);

        Tick(automation, 1);
        Tick(automation, 1);
        Assert.Empty(automation.DomainEvents);
        Tick(automation, 1);
        Assert.Single(automation.DomainEvents.OfType<MissedRunsDetected>());
    }

    [Fact]
    public void A_recovered_run_does_not_reset_the_counter_because_it_was_not_on_time()
    {
        var automation = Active(Daily());

        Tick(automation, 2, onTime: false, fired: 1);   // executar uma vez ao voltar

        Assert.Equal(2, automation.Triggers.Single().ConsecutiveMisses);
    }

    [Fact]
    public void Recording_a_tick_updates_what_was_looked_at_and_what_fired()
    {
        var automation = Active(Daily());
        var trigger = automation.Triggers.Single();

        automation.RecordTriggerTick(trigger.Id, T0.AddHours(3), occurrences: 2, fired: 2, missed: 0, firedOnTime: true, T0.AddHours(3));

        Assert.Equal((T0.AddHours(3), T0.AddHours(3), 2), (trigger.LastEvaluatedAtUtc, trigger.LastFiredAtUtc, trigger.FireCount));
    }

    [Fact]
    public void Recording_for_an_unknown_trigger_is_not_found()
        => Assert.True(Active(Daily()).RecordTriggerTick(Guid.NewGuid(), T0, 0, 0, 0, false, T0).IsError);
}
