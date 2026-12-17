using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.EnqueueDueRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BackgroundJobs;
using ExtendFile.Noctua.BackgroundJobs.Execution;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>O agendador de verdade (banco, MediatR, admissão) com relógio falso: disparo, vigência e execuções perdidas.</summary>
public class SchedulerTests : IAsyncLifetime
{
    private static DateTime U(int day, int hour, int minute = 0, int second = 0) => new(2026, 12, day, hour, minute, second, DateTimeKind.Utc);

    private RunEngineKit _kit = null!;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await _kit.SetLimitsAsync();   // fuso da instância = UTC
        _kit.Clock.Set(U(16, 0));
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private static object FixedTimes(params string[] times) => new { schedule = new { type = "FixedTimes", times } };
    private static object Hourly(int minutes = 60) => new { schedule = new { type = "Interval", everyMinutes = minutes } };

    private Task<Guid> AutomationAsync(object[] triggers, object? settings = null, bool activate = true)
        => _kit.CreateAutomationAsync(steps: [Step("pesquisa")], triggers: triggers, settings: settings, activate: activate);

    private async Task<EnqueueDueRunsResult> TickAsync(DateTime now)
    {
        _kit.Clock.Set(now);
        var result = await _kit.SendAsync(new EnqueueDueRunsCommand());
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value;
    }

    private async Task<IReadOnlyList<RunResponse>> RunsOfAsync(Guid automationId)
    {
        var response = await _kit.Client.GetAsync($"/api/v1/runs?automationId={automationId}&pageSize=100");
        var page = await ReadAsync(response);
        var runs = new List<RunResponse>();
        foreach (var item in page.GetProperty("items").EnumerateArray())
            runs.Add(await _kit.GetRunAsync(item.GetProperty("id").GetGuid()));

        return runs.OrderBy(r => r.ScheduledAtUtc).ToList();
    }

    private async Task<ExtendFile.Noctua.Domain.Modules.Automation.Entities.Trigger> TriggerAsync(Guid automationId, int index = 0)
        => await _kit.WithScopeAsync(async sp =>
        {
            var automation = await sp.GetRequiredService<IUnitOfWork>().AutomationRepository.GetByIdAsync(automationId);
            return automation!.Triggers.OrderBy(t => t.Position).ElementAt(index);
        });

    // ---------- disparo (RN-G01)

    [Fact]
    public async Task A_fixed_time_fires_within_the_tick_after_the_hour_with_the_planned_time_and_the_trigger()
    {
        var id = await AutomationAsync([FixedTimes("01:00")]);

        Assert.Equal(0, (await TickAsync(U(16, 0, 59, 30))).Admitted);
        var due = await TickAsync(U(16, 1, 0, 20));

        Assert.Equal(1, due.Admitted);
        var run = Assert.Single(await RunsOfAsync(id));
        Assert.Equal((RunState.Queued, TriggerKind.Schedule, U(16, 1)), (run.State, run.Trigger, run.ScheduledAtUtc));
        Assert.False(run.IsTest);
        var trigger = await TriggerAsync(id);
        Assert.Equal((1, U(16, 1, 0, 20), U(16, 1, 0, 20)), (trigger.FireCount, trigger.LastFiredAtUtc, trigger.LastEvaluatedAtUtc));
    }

    [Fact]
    public async Task Ticks_repeated_at_the_same_moment_or_after_a_restart_never_fire_the_same_occurrence_twice()
    {
        var id = await AutomationAsync([FixedTimes("01:00")]);

        await TickAsync(U(16, 1, 0, 10));
        await TickAsync(U(16, 1, 0, 10));
        await TickAsync(U(16, 1, 0, 40));
        using var restarted = await RestartAsync(_kit);
        restarted.Clock.Set(U(16, 1, 1));
        await restarted.SendAsync(new EnqueueDueRunsCommand());

        Assert.Single(await RunsOfAsync(id));
        Assert.Equal(1, (await TriggerAsync(id)).FireCount);
    }

    [Fact]
    public async Task The_next_day_fires_again()
    {
        var id = await AutomationAsync([FixedTimes("01:00")]);

        await TickAsync(U(16, 1, 0, 10));
        await TickAsync(U(17, 1, 0, 10));

        Assert.Equal([U(16, 1), U(17, 1)], (await RunsOfAsync(id)).Select(r => r.ScheduledAtUtc));
    }

    [Fact]
    public async Task A_paused_automation_creates_no_run_and_nothing_catches_up_when_it_is_resumed()
    {
        var id = await AutomationAsync([FixedTimes("01:00")]);
        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/automations/{id}/pause", null));

        await TickAsync(U(16, 1, 0, 10));
        Assert.Empty(await RunsOfAsync(id));

        _kit.Clock.Set(U(16, 9));
        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/automations/{id}/resume", null));
        await TickAsync(U(16, 9, 0, 20));

        Assert.Empty(await RunsOfAsync(id));   // o que passou enquanto estava pausada não é "perdido"
        Assert.Equal(0, (await TriggerAsync(id)).ConsecutiveMisses);
    }

    [Fact]
    public async Task A_draft_and_a_manual_only_automation_never_fire()
    {
        var draft = await AutomationAsync([FixedTimes("01:00")], activate: false);
        var manual = await AutomationAsync([new { schedule = new { type = "Manual" } }]);

        var due = await TickAsync(U(16, 1, 0, 10));

        Assert.Equal(0, due.Admitted);
        Assert.Empty(await RunsOfAsync(draft));
        Assert.Empty(await RunsOfAsync(manual));
    }

    [Fact]
    public async Task An_interval_trigger_fires_from_the_moment_it_was_activated()
    {
        var id = await AutomationAsync([Hourly(30)]);

        await TickAsync(U(16, 0, 29, 50));
        Assert.Empty(await RunsOfAsync(id));

        await TickAsync(U(16, 0, 30, 10));
        await TickAsync(U(16, 1, 0, 10));

        Assert.Equal([U(16, 0, 30), U(16, 1)], (await RunsOfAsync(id)).Select(r => r.ScheduledAtUtc));
    }

    [Fact]
    public async Task A_trigger_added_to_an_already_active_automation_does_not_catch_up_the_past()
    {
        var id = await AutomationAsync([new { schedule = new { type = "Manual" } }]);
        _kit.Clock.Set(U(16, 5));
        var current = await GetAutomationAsync(id);
        var update = JsonSerializer.Deserialize<Dictionary<string, object?>>(current.GetProperty("definition").GetRawText())!;
        update["triggers"] = new object[] { FixedTimes("01:00") };
        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{id}", update));

        await TickAsync(U(16, 5, 0, 20));
        Assert.Empty(await RunsOfAsync(id));
        Assert.Equal(0, (await TriggerAsync(id)).ConsecutiveMisses);

        await TickAsync(U(17, 1, 0, 20));
        Assert.Equal([U(17, 1)], (await RunsOfAsync(id)).Select(r => r.ScheduledAtUtc));
    }

    private async Task<JsonElement> GetAutomationAsync(Guid id) => await ReadAsync(await _kit.Client.GetAsync($"/api/v1/automations/{id}"));

    // ---------- vigência (RN-G04)

    [Fact]
    public async Task Nothing_fires_before_the_start_nor_after_the_end()
    {
        var window = new { schedule = new { type = "FixedTimes", times = new[] { "01:00" } }, startsAtUtc = U(17, 0), endsAtUtc = U(18, 12) };
        var id = await AutomationAsync([window]);

        await TickAsync(U(16, 1, 0, 10));
        Assert.Empty(await RunsOfAsync(id));

        await TickAsync(U(17, 1, 0, 10));
        await TickAsync(U(18, 1, 0, 10));
        await TickAsync(U(19, 1, 0, 10));

        Assert.Equal([U(17, 1), U(18, 1)], (await RunsOfAsync(id)).Select(r => r.ScheduledAtUtc));
    }

    [Fact]
    public async Task The_maximum_number_of_runs_stops_the_trigger()
    {
        var capped = new { schedule = new { type = "FixedTimes", times = new[] { "01:00" } }, maxRuns = 2 };
        var id = await AutomationAsync([capped]);

        for (var day = 16; day <= 20; day++)
            await TickAsync(U(day, 1, 0, 10));

        Assert.Equal([U(16, 1), U(17, 1)], (await RunsOfAsync(id)).Select(r => r.ScheduledAtUtc));
    }

    [Fact]
    public async Task A_one_time_trigger_fires_once_and_disables_itself()
    {
        var id = await AutomationAsync([new { schedule = new { type = "OneTime", runAtUtc = U(16, 3) } }]);

        await TickAsync(U(16, 3, 0, 10));
        await TickAsync(U(17, 3, 0, 10));

        Assert.Single(await RunsOfAsync(id));
        Assert.True((await TriggerAsync(id)).Disabled);
    }

    // ---------- máquina desligada (RN-G05 a RN-G07)

    private async Task<(Guid Id, DateTime Back)> PoweredOffAsync(string? policy)
    {
        // Ativada à 00:00; ocorrências às 01:00, 03:00 e 05:00; a máquina volta às 07:40.
        var settings = policy is null ? null : new { missedRunPolicy = policy, overlapPolicy = "Queue" };
        var id = await AutomationAsync([FixedTimes("01:00", "03:00", "05:00")], settings);
        return (id, U(16, 7, 40));
    }

    [Fact]
    public async Task Run_once_is_the_default_and_fires_a_single_run_for_the_most_recent_missed_occurrence()
    {
        var (id, back) = await PoweredOffAsync(policy: null);

        var due = await TickAsync(back);

        Assert.Equal((1, 3), (due.Admitted, due.Missed));
        var run = Assert.Single(await RunsOfAsync(id));
        Assert.Equal(U(16, 5), run.ScheduledAtUtc);
    }

    [Fact]
    public async Task The_recovered_run_is_marked_late_with_the_planned_and_the_real_time()
    {
        var (id, back) = await PoweredOffAsync(policy: null);
        await TickAsync(back);
        var runId = (await RunsOfAsync(id)).Single().Id;

        var run = await _kit.AdvanceAsync(runId);

        Assert.True(run.WasDelayed);
        Assert.Equal((U(16, 5), back), (run.ScheduledAtUtc, run.StartedAtUtc));
    }

    [Fact]
    public async Task A_run_started_on_time_is_not_marked_late()
    {
        var id = await AutomationAsync([FixedTimes("01:00")]);
        await TickAsync(U(16, 1, 0, 20));
        var runId = (await RunsOfAsync(id)).Single().Id;

        var run = await _kit.AdvanceAsync(runId);

        Assert.False(run.WasDelayed);
    }

    [Fact]
    public async Task The_ignore_policy_creates_nothing_for_missed_occurrences()
    {
        var (id, back) = await PoweredOffAsync("Ignore");

        var due = await TickAsync(back);

        Assert.Equal((0, 3), (due.Admitted, due.Missed));
        Assert.Empty(await RunsOfAsync(id));
        Assert.Equal(back, (await TriggerAsync(id)).LastEvaluatedAtUtc);   // não tenta recuperar no tique seguinte
        Assert.Equal(0, (await TickAsync(back.AddSeconds(30))).Admitted);
    }

    [Fact]
    public async Task Run_all_fires_each_missed_occurrence_up_to_ten_most_recent_in_chronological_order()
    {
        var id = await AutomationAsync([Hourly(60)], new { missedRunPolicy = "RunAll", overlapPolicy = "Queue" });

        var due = await TickAsync(U(16, 0).AddHours(15).AddMinutes(10));   // 15 ocorrências vencidas

        Assert.Equal((10, 15), (due.Admitted, due.Missed));
        var runs = await RunsOfAsync(id);
        Assert.Equal(Enumerable.Range(6, 10).Select(h => U(16, h)), runs.Select(r => r.ScheduledAtUtc));
    }

    [Fact]
    public async Task The_warning_comes_on_the_third_consecutive_miss_and_a_run_on_time_resets_the_counter()
    {
        var id = await AutomationAsync([FixedTimes("03:00")], new { missedRunPolicy = "Ignore" });

        await TickAsync(U(16, 8));
        await TickAsync(U(17, 8));
        Assert.Empty(_kit.Events.Missed);

        await TickAsync(U(18, 8));
        var detected = Assert.Single(_kit.Events.Missed);
        Assert.Equal((id, 3), (detected.AutomationId, detected.ConsecutiveMisses));

        await TickAsync(U(19, 3, 0, 10));   // dispara no horário (a política ignora só as perdidas)
        Assert.Equal(0, (await TriggerAsync(id)).ConsecutiveMisses);
        Assert.Single(await RunsOfAsync(id));
    }

    [Fact]
    public async Task Misses_below_three_do_not_warn_and_an_interrupted_streak_starts_over()
    {
        var id = await AutomationAsync([FixedTimes("03:00")], new { missedRunPolicy = "Ignore" });

        await TickAsync(U(16, 8));
        await TickAsync(U(17, 3, 0, 5));   // no horário: zera
        await TickAsync(U(18, 8));
        await TickAsync(U(19, 8));

        Assert.Empty(_kit.Events.Missed);
        Assert.Equal(2, (await TriggerAsync(id)).ConsecutiveMisses);
    }

    // ---------- sobreposição (RN-G08) e o tique do SchedulerJob

    [Fact]
    public async Task The_overlap_policy_still_applies_to_scheduled_runs()
    {
        var id = await AutomationAsync([FixedTimes("01:00", "02:00")]);   // padrão: pular se a anterior ainda roda

        await TickAsync(U(16, 1, 0, 10));
        await TickAsync(U(16, 2, 0, 10));

        var runs = await RunsOfAsync(id);
        Assert.Equal([RunState.Queued, RunState.Skipped], runs.Select(r => r.State));
    }

    [Fact]
    public async Task The_scheduler_job_wakes_waiting_runs_and_fires_due_triggers_in_the_same_tick()
    {
        var waitingAutomation = await _kit.CreateAutomationAsync(steps:
        [
            new Dictionary<string, object?>(Step("a")) { ["links"] = new object[] { new { to = "b", timing = new { delayMinutes = 30 } } } },
            Step("b")
        ]);
        var dueAutomation = await AutomationAsync([FixedTimes("01:00")]);
        var created = await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow.RunNowCommand(
            waitingAutomation, new ExtendFile.Noctua.Application.Modules.Execution.Requests.RunAutomationRequest(null)));
        var waitingRun = await _kit.AdvanceAsync(created.Value.Id);
        Assert.Equal(RunState.Waiting, waitingRun.State);

        _kit.Clock.Set(U(16, 1, 0, 30));   // passou do atraso de 30 min e do horário fixo
        var job = new SchedulerJob(
            _kit.Factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new BackgroundJobsSettings { SchedulerIntervalSeconds = 1 },
            _kit.Factory.Services.GetRequiredService<ILoggerManager>());

        await job.StartAsync(CancellationToken.None);
        var done = await ClaudeTestKit.WaitUntilAsync(() =>
            _kit.StateOfAsync(created.Value.Id).GetAwaiter().GetResult() == RunState.Queued
            && RunsOfAsync(dueAutomation).GetAwaiter().GetResult().Count == 1, TimeSpan.FromSeconds(15));
        await job.StopAsync(CancellationToken.None);

        Assert.True(done);
    }

    [Fact]
    public async Task Trigger_state_columns_come_from_the_migration()
    {
        var id = await AutomationAsync([FixedTimes("01:00")]);
        await TickAsync(U(16, 1, 0, 10));

        var columns = await _kit.WithScopeAsync(async sp =>
        {
            var context = sp.GetRequiredService<ExtendFile.Noctua.Infrastructure.Context.AppDbContext>();
            return await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Triggers')").ToListAsync();
        });

        foreach (var column in new[] { "AnchorUtc", "LastEvaluatedAtUtc", "LastFiredAtUtc", "FireCount", "ConsecutiveMisses", "Disabled" })
            Assert.Contains(column, columns);

        var runColumns = await _kit.WithScopeAsync(async sp =>
        {
            var context = sp.GetRequiredService<ExtendFile.Noctua.Infrastructure.Context.AppDbContext>();
            return await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Runs')").ToListAsync();
        });
        Assert.Contains("OriginRunId", runColumns);
        Assert.Contains("TriggerId", runColumns);
        Assert.Equal(1, (await TriggerAsync(id)).FireCount);
    }
}
