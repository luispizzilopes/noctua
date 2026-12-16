using ExtendFile.Noctua.Application.Modules.Automation.Commands.PauseAutomation;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.CancelRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RerunRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Avanço passo a passo, falhas, espera, cancelamento, pausa e reexecução, com o executor de etapas falso.</summary>
public class RunAdvanceTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Guid> RunNowAsync(Guid automationId, Dictionary<string, string>? variables = null)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var result = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(variables)));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value.Id;
    }

    private static StepOutcome ConfigFailure() => StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "configuração inválida"));

    // ---------- 4.1 avanço passo a passo

    [Fact]
    public async Task Two_step_flow_runs_one_step_per_advance_saving_each_result_before_the_next()
    {
        var id = await _kit.CreateAutomationAsync();
        var runId = await RunNowAsync(id);

        var afterFirst = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Queued, afterFirst.State);
        Assert.Equal("plano", afterFirst.NextStepKey);
        var research = Assert.Single(afterFirst.Steps);
        Assert.Equal(StepRunState.Succeeded, research.State);
        Assert.Equal("ok pesquisa", research.Output!.Summary);
        Assert.Equal(["pesquisa"], _kit.Executor.CalledKeys);
        Assert.Equal(runId, Assert.Single(_kit.Singleton<IRunQueue>().Snapshot()).RunId);

        var afterSecond = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Completed, afterSecond.State);
        Assert.Equal(["pesquisa", "plano"], _kit.Executor.CalledKeys);
        Assert.Equal("ok pesquisa", _kit.Executor.Calls[1].PreviousOutputs["pesquisa"].Summary);
        Assert.Equal(2, afterSecond.Steps.Count);
        Assert.NotNull(afterSecond.FinishedAtUtc);
        Assert.Empty(_kit.Singleton<IRunQueue>().Snapshot());
    }

    [Fact]
    public async Task Advancing_a_run_that_is_not_queued_does_nothing()
    {
        var id = await _kit.CreateAutomationAsync();
        var runId = await RunNowAsync(id);
        await _kit.AdvanceAsync(runId);
        await _kit.AdvanceAsync(runId);

        var again = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Completed, again.State);
        Assert.Equal(2, _kit.Executor.Calls.Count);
    }

    [Fact]
    public async Task Configuration_failure_fails_the_run_immediately_with_the_reason()
    {
        var id = await _kit.CreateAutomationAsync();
        _kit.Executor.Script("pesquisa", ConfigFailure());
        var runId = await RunNowAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal("configuração inválida", run.Reason);
        Assert.Equal(StepRunState.Failed, run.Steps.Single().State);
        Assert.Equal("pesquisa", run.NextStepKey);
    }

    [Fact]
    public async Task Temporary_failure_retries_the_step_until_the_attempts_run_out()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", maxRetries: 1)]);
        var temporary = StepOutcome.Failed(new StepFailure(FailureKind.Temporary, "rede"));
        _kit.Executor.Script("pesquisa", temporary, temporary, temporary);
        var runId = await RunNowAsync(id);

        var afterFirst = await _kit.AdvanceAsync(runId);
        await WakeAfterAsync(runId, TimeSpan.FromMinutes(1));
        var afterRetry = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Waiting, afterFirst.State);
        Assert.Equal(RunState.Failed, afterRetry.State);
        Assert.Equal([1, 2], afterRetry.Steps.Select(s => s.Attempt));
    }

    [Fact]
    public async Task Temporary_failures_wait_longer_each_time_up_to_thirty_minutes()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", maxRetries: 10)]);
        var temporary = StepOutcome.Failed(new StepFailure(FailureKind.Temporary, "rede"));
        _kit.Executor.Script("pesquisa", Enumerable.Repeat(temporary, 8).ToArray());
        var runId = await RunNowAsync(id);

        var waits = new List<double>();
        for (var attempt = 0; attempt < 7; attempt++)
        {
            var run = await _kit.AdvanceAsync(runId);
            Assert.Equal(RunState.Waiting, run.State);
            var wait = run.ResumeAtUtc!.Value - _kit.Clock.UtcNow;
            waits.Add(wait.TotalMinutes);
            await WakeAfterAsync(runId, wait);
        }

        Assert.Equal([1, 2, 4, 8, 16, 30, 30], waits);
    }

    private async Task WakeAfterAsync(Guid runId, TimeSpan wait)
    {
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(runId));
        _kit.Clock.Advance(wait - TimeSpan.FromSeconds(1));
        Assert.Equal(0, (await _kit.SendAsync(new WakeWaitingRunsCommand())).Value);
        _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, (await _kit.SendAsync(new WakeWaitingRunsCommand())).Value);
        Assert.Equal(runId, Assert.Single(_kit.Singleton<IRunQueue>().Snapshot()).RunId);
        Assert.True(_kit.Singleton<IRunQueue>().TryTake(_ => true, out _));
    }

    [Fact]
    public async Task A_retry_that_succeeds_continues_the_flow()
    {
        var id = await _kit.CreateAutomationAsync();
        _kit.Executor.Script("pesquisa", StepOutcome.Failed(new StepFailure(FailureKind.Temporary, "rede")));
        var runId = await RunNowAsync(id);

        await _kit.AdvanceAsync(runId);
        await WakeAfterAsync(runId, TimeSpan.FromMinutes(1));
        await _kit.AdvanceAsync(runId);
        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["pesquisa", "pesquisa", "plano"], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task Usage_limit_pauses_the_whole_queue_without_spending_an_attempt()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", maxRetries: 0)]);
        var until = _kit.Clock.UtcNow.AddHours(3);
        _kit.Executor.Script("pesquisa", StepOutcome.Failed(new StepFailure(FailureKind.UsageLimit, "limite de uso", until)));
        var runId = await RunNowAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Queued, run.State);
        Assert.Equal(until, _kit.Singleton<IRunQueue>().PausedUntilUtc);
    }

    [Fact]
    public async Task Failure_of_an_optional_step_lets_the_flow_continue_and_ends_completed_with_failures()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", to: "plano", optional: true), Step("plano")]);
        _kit.Executor.Script("pesquisa", ConfigFailure());
        var runId = await RunNowAsync(id);

        await _kit.AdvanceAsync(runId);
        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.CompletedWithFailures, run.State);
        Assert.Equal(["pesquisa", "plano"], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task Unexpected_executor_exception_becomes_a_temporary_failure_not_a_crash()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", maxRetries: 0)]);
        _kit.Executor.ThrowOn("pesquisa");
        var runId = await RunNowAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(FailureKind.Temporary, run.Steps.Single().Failure!.Kind);
        Assert.Equal(StepRunState.Failed, run.Steps.Single().State);
    }

    // ---------- 4.3 retomada após espera

    [Fact]
    public async Task Waiting_run_returns_to_the_queue_within_the_tick_after_its_resume_time()
    {
        var id = await _kit.CreateAutomationAsync();
        _kit.Resolver.WaitAfter = ("pesquisa", TimeSpan.FromMinutes(30));
        var runId = await RunNowAsync(id);

        var waiting = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Waiting, waiting.State);
        Assert.Equal(_kit.Clock.UtcNow.AddMinutes(30), waiting.ResumeAtUtc);
        Assert.Empty(_kit.Singleton<IRunQueue>().Snapshot());

        _kit.Clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(0, (await _kit.SendAsync(new WakeWaitingRunsCommand())).Value);
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(runId));

        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, (await _kit.SendAsync(new WakeWaitingRunsCommand())).Value);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));
        Assert.Equal(runId, Assert.Single(_kit.Singleton<IRunQueue>().Snapshot()).RunId);

        Assert.Equal(RunState.Completed, (await _kit.AdvanceAsync(runId)).State);
    }

    // ---------- 5.2 cancelamento

    [Fact]
    public async Task Cancelling_a_queued_run_ends_it_at_once_and_removes_it_from_the_queue()
    {
        var id = await _kit.CreateAutomationAsync();
        var runId = await RunNowAsync(id);

        var result = await _kit.SendAsync(new CancelRunCommand(runId));

        Assert.Equal(RunState.Cancelled, result.Value.State);
        Assert.Empty(_kit.Singleton<IRunQueue>().Snapshot());
        Assert.Empty(_kit.Executor.Calls);
    }

    [Fact]
    public async Task Cancelling_a_running_step_signals_the_executor_and_lists_the_partial_changes()
    {
        var id = await _kit.CreateAutomationAsync();
        _kit.Executor.Hold("pesquisa");
        var runId = await RunNowAsync(id);
        var advancing = Task.Run(() => _kit.AdvanceAsync(runId));
        Assert.True(await _kit.Executor.WaitForCallAsync("pesquisa"));
        Assert.Equal(RunState.Running, await _kit.StateOfAsync(runId));

        var cancel = await _kit.SendAsync(new CancelRunCommand(runId));
        var run = await advancing.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.False(cancel.IsError);
        Assert.True(_kit.Executor.Tokens.Single().IsCancellationRequested);
        Assert.Equal(RunState.Cancelled, run.State);
        Assert.Equal(StepRunState.Cancelled, run.Steps.Single().State);
        Assert.Equal(["arquivo-parcial-pesquisa.md", "branch noctua/parcial"], run.PartialChanges);
        Assert.Equal("cancelada pelo usuário", run.Reason);
        Assert.Equal(["pesquisa"], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task Cancelling_a_finished_or_unknown_run_is_refused()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        var runId = await RunNowAsync(id);
        await _kit.AdvanceAsync(runId);

        var finished = await _kit.SendAsync(new CancelRunCommand(runId));
        var unknown = await _kit.SendAsync(new CancelRunCommand(Guid.NewGuid()));

        Assert.Equal("Run.InvalidTransition", finished.FirstError.Code);
        Assert.Equal("Run.NotFound", unknown.FirstError.Code);
    }

    // ---------- 5.3 pausar com execução em andamento

    [Fact]
    public async Task Pausing_and_cancelling_ends_the_running_run_as_cancelled()
    {
        var id = await _kit.CreateAutomationAsync();
        var runId = await RunNowAsync(id);

        var result = await _kit.SendAsync(new PauseAutomationCommand(id, CancelRunning: true));

        Assert.False(result.IsError);
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(id));
        Assert.Equal(RunState.Cancelled, await _kit.StateOfAsync(runId));
        Assert.Empty(_kit.Singleton<IRunQueue>().Snapshot());
    }

    [Fact]
    public async Task Pausing_and_letting_it_finish_keeps_the_run_going()
    {
        var id = await _kit.CreateAutomationAsync();
        var runId = await RunNowAsync(id);

        var result = await _kit.SendAsync(new PauseAutomationCommand(id));

        Assert.False(result.IsError);
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(id));
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));
        await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Completed, (await _kit.AdvanceAsync(runId)).State);
    }

    [Fact]
    public async Task Pausing_and_cancelling_while_a_step_runs_interrupts_the_step()
    {
        var id = await _kit.CreateAutomationAsync();
        _kit.Executor.Hold("pesquisa");
        var runId = await RunNowAsync(id);
        var advancing = Task.Run(() => _kit.AdvanceAsync(runId));
        await _kit.Executor.WaitForCallAsync("pesquisa");

        await _kit.SendAsync(new PauseAutomationCommand(id, CancelRunning: true));
        var run = await advancing.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(RunState.Cancelled, run.State);
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(id));
    }

    // ---------- 5.4 reexecução

    [Fact]
    public async Task Rerun_from_the_failed_step_reuses_earlier_outputs_without_calling_the_executor_for_them()
    {
        var id = await _kit.CreateAutomationAsync();
        _kit.Executor.Script("plano", ConfigFailure());
        var original = await RunNowAsync(id);
        await _kit.AdvanceAsync(original);
        Assert.Equal(RunState.Failed, (await _kit.AdvanceAsync(original)).State);
        Assert.Equal(["pesquisa", "plano"], _kit.Executor.CalledKeys);

        var rerun = (await _kit.SendAsync(new RerunRunCommand(original, new RerunRequest(FromFailedStep: true)))).Value;

        Assert.Equal(original, rerun.RerunOfId);
        Assert.Equal(TriggerKind.Rerun, rerun.Trigger);
        Assert.Equal("plano", rerun.StartFromStepKey);
        Assert.Equal("plano", rerun.NextStepKey);
        Assert.Equal(RunState.Queued, rerun.State);
        var reused = Assert.Single(rerun.Steps);
        Assert.Equal(StepRunState.Reused, reused.State);
        Assert.Equal("pesquisa", reused.StepKey);

        var finished = await _kit.AdvanceAsync(rerun.Id);

        Assert.Equal(RunState.Completed, finished.State);
        Assert.Equal(["pesquisa", "plano", "plano"], _kit.Executor.CalledKeys);
        Assert.Equal("ok pesquisa", _kit.Executor.Calls[2].PreviousOutputs["pesquisa"].Summary);
    }

    [Fact]
    public async Task Rerun_from_the_start_runs_every_step_again_on_the_same_version()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", to: "plano"), Step("plano")]);
        var original = await RunNowAsync(id);
        await _kit.AdvanceAsync(original);
        await _kit.AdvanceAsync(original);

        var rerun = (await _kit.SendAsync(new RerunRunCommand(original, new RerunRequest()))).Value;
        await _kit.AdvanceAsync(rerun.Id);
        await _kit.AdvanceAsync(rerun.Id);

        Assert.Empty(rerun.Steps);
        Assert.Equal("pesquisa", rerun.NextStepKey);
        Assert.Equal(1, rerun.AutomationVersion);
        Assert.Equal(["pesquisa", "plano", "pesquisa", "plano"], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task Rerun_is_refused_for_a_run_that_has_not_finished_or_did_not_stop_at_a_step()
    {
        var id = await _kit.CreateAutomationAsync();
        var queued = await RunNowAsync(id);
        var notFinal = await _kit.SendAsync(new RerunRunCommand(queued, new RerunRequest()));
        await _kit.AdvanceAsync(queued);
        await _kit.AdvanceAsync(queued);

        var completed = await _kit.SendAsync(new RerunRunCommand(queued, new RerunRequest(FromFailedStep: true)));

        Assert.Equal("Run.NotFinal", notFinal.FirstError.Code);
        Assert.Equal("Run.NothingToResume", completed.FirstError.Code);
        Assert.Equal("Run.NotFound", (await _kit.SendAsync(new RerunRunCommand(Guid.NewGuid(), new RerunRequest()))).FirstError.Code);
    }

    // ---------- 6.1 suspensão por falhas seguidas

    private async Task<RunState> FinishRunAsync(Guid automationId, params StepOutcome[] outcomes)
    {
        _kit.Executor.Script("pesquisa", outcomes);
        var runId = await RunNowAsync(automationId);
        while (await _kit.StateOfAsync(runId) is RunState.Queued)
            await _kit.AdvanceAsync(runId);
        return await _kit.StateOfAsync(runId);
    }

    [Fact]
    public async Task Fifth_consecutive_failure_suspends_the_automation()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);

        for (var i = 1; i <= 4; i++)
        {
            Assert.Equal(RunState.Failed, await FinishRunAsync(id, ConfigFailure()));
            Assert.Equal("Active", await _kit.AutomationStatusAsync(id));
        }

        Assert.Equal(RunState.Failed, await FinishRunAsync(id, ConfigFailure()));

        Assert.Equal("Suspended", await _kit.AutomationStatusAsync(id));
    }

    [Fact]
    public async Task A_completed_run_resets_the_failure_count()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        for (var i = 0; i < 4; i++)
            await FinishRunAsync(id, ConfigFailure());

        Assert.Equal(RunState.Completed, await FinishRunAsync(id, StepOutcome.Succeeded(new StepOutput("ok"))));
        for (var i = 0; i < 4; i++)
            await FinishRunAsync(id, ConfigFailure());

        Assert.Equal("Active", await _kit.AutomationStatusAsync(id));
        await FinishRunAsync(id, ConfigFailure());
        Assert.Equal("Suspended", await _kit.AutomationStatusAsync(id));
    }

    [Fact]
    public async Task Cancelled_runs_do_not_reset_or_count_toward_the_streak()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        for (var i = 0; i < 2; i++)
            await FinishRunAsync(id, ConfigFailure());

        var cancelled = await RunNowAsync(id);
        await _kit.SendAsync(new CancelRunCommand(cancelled));
        for (var i = 0; i < 2; i++)
            await FinishRunAsync(id, ConfigFailure());
        Assert.Equal("Active", await _kit.AutomationStatusAsync(id));

        await FinishRunAsync(id, ConfigFailure());

        Assert.Equal("Suspended", await _kit.AutomationStatusAsync(id));
    }
}
