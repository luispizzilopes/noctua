using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.RunTestData;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>A máquina de estados do Run: toda transição do diagrama e as que ele não prevê.</summary>
public class RunAggregateTests
{
    private static readonly RunState[] All = Enum.GetValues<RunState>();

    private static readonly RunState[] Finals =
    [
        RunState.Completed, RunState.CompletedWithoutAction, RunState.CompletedWithFailures, RunState.Failed,
        RunState.Rejected, RunState.Cancelled, RunState.Expired, RunState.Skipped
    ];

    [Fact]
    public void New_run_is_scheduled_and_announces_itself()
    {
        var run = Run.Create(Guid.NewGuid(), "Pesquisa", 3, null, TriggerKind.Manual, false, AutomationPriority.High, Now, null, "a", null, Now);

        Assert.Equal(RunState.Scheduled, run.State);
        Assert.Equal(3, run.AutomationVersion);
        Assert.Equal("a", run.NextStepKey);
        var changed = Assert.IsType<RunStateChanged>(Assert.Single(run.DomainEvents));
        Assert.Null(changed.From);
        Assert.Equal(RunState.Scheduled, changed.To);
    }

    [Theory]
    [InlineData(RunState.Scheduled)]
    [InlineData(RunState.Running)]
    [InlineData(RunState.Waiting)]
    [InlineData(RunState.AwaitingApproval)]
    public void Queue_is_allowed_from_every_state_that_can_return_to_the_queue(RunState from)
    {
        var run = InState(from);
        var wsp = Guid.NewGuid();
        run.SetNextStep("plano", wsp);

        Assert.False(run.Queue(Now).IsError);

        Assert.Equal(RunState.Queued, run.State);
        var queued = run.DomainEvents.OfType<RunQueued>().Single();
        Assert.Equal(wsp, queued.WorkspaceId);
        Assert.Null(run.ResumeAtUtc);
    }

    [Fact]
    public void Start_moves_queued_to_running_and_marks_a_late_start()
    {
        var run = NewRun(scheduledAt: Now.AddMinutes(-10));
        run.Queue(Now);

        Assert.False(run.Start(Now).IsError);

        Assert.Equal(RunState.Running, run.State);
        Assert.Equal(Now, run.StartedAtUtc);
        Assert.True(run.WasDelayed);
        Assert.Contains(run.DomainEvents, e => e is RunStarted);
    }

    [Fact]
    public void Start_on_time_is_not_delayed_and_keeps_the_first_start_after_a_requeue()
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        run.Queue(Now.AddMinutes(5));
        run.Start(Now.AddMinutes(6));

        Assert.False(run.WasDelayed);
        Assert.Equal(Now, run.StartedAtUtc);
    }

    [Fact]
    public void Steps_are_recorded_with_growing_attempts()
    {
        var run = InState(RunState.Running);
        var stepId = Guid.NewGuid();

        var first = run.BeginStep(stepId, "pesquisa", null, Now).Value;
        run.CompleteStep(first.Id, StepRunState.Failed, null, new StepFailure(FailureKind.Temporary, "rede"), Now);
        var second = run.BeginStep(stepId, "pesquisa", null, Now).Value;
        var done = run.CompleteStep(second.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);

        Assert.False(done.IsError);
        Assert.Equal([1, 2], run.StepRuns.Select(s => s.Attempt));
        Assert.Equal(2, run.AttemptsFor("pesquisa", null));
        Assert.Equal(StepRunState.Succeeded, run.LastStepRun!.State);
        Assert.Equal(RunState.Running, run.State);
    }

    [Fact]
    public void Completing_an_unknown_or_already_closed_step_is_refused()
    {
        var run = InState(RunState.Running);
        var step = run.BeginStep(Guid.NewGuid(), "a", null, Now).Value;
        run.CompleteStep(step.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);

        Assert.True(run.CompleteStep(step.Id, StepRunState.Succeeded, null, null, Now).IsError);
        Assert.True(run.CompleteStep(Guid.NewGuid(), StepRunState.Succeeded, null, null, Now).IsError);
    }

    [Fact]
    public void Wait_parks_the_run_with_the_resume_time()
    {
        var run = InState(RunState.Running);

        Assert.False(run.WaitUntil(Now.AddMinutes(30), Now).IsError);

        Assert.Equal(RunState.Waiting, run.State);
        Assert.Equal(Now.AddMinutes(30), run.ResumeAtUtc);
    }

    [Theory]
    [InlineData(RunState.Completed)]
    [InlineData(RunState.CompletedWithoutAction)]
    [InlineData(RunState.CompletedWithFailures)]
    [InlineData(RunState.Failed)]
    public void Running_can_finish_in_any_completion_state(RunState final)
    {
        var run = InState(RunState.Running);

        Assert.False(run.Finish(final, "motivo", Now).IsError);

        Assert.Equal(final, run.State);
        Assert.Equal("motivo", run.Reason);
        Assert.Equal(Now, run.FinishedAtUtc);
        var finished = run.DomainEvents.OfType<RunFinished>().Single();
        Assert.Equal(final, finished.State);
    }

    [Theory]
    [InlineData(RunState.Rejected)]
    [InlineData(RunState.Expired)]
    public void Approval_can_end_as_rejected_or_expired(RunState final)
    {
        var run = InState(RunState.AwaitingApproval);

        Assert.False(run.Finish(final, null, Now).IsError);
        Assert.Equal(final, run.State);
    }

    [Fact]
    public void Failed_is_allowed_from_any_non_final_state_but_completion_is_not()
    {
        foreach (var state in All.Where(s => !s.IsFinal()))
        {
            Assert.False(InState(state).Finish(RunState.Failed, "x", Now).IsError, state.ToString());
            if (state != RunState.Running)
                Assert.True(InState(state).Finish(RunState.Completed, "x", Now).IsError, state.ToString());
        }
    }

    [Fact]
    public void Rejected_and_expired_only_from_awaiting_approval()
    {
        foreach (var state in All.Where(s => s != RunState.AwaitingApproval))
        {
            Assert.True(InState(state).Finish(RunState.Rejected, null, Now).IsError, state.ToString());
            Assert.True(InState(state).Finish(RunState.Expired, null, Now).IsError, state.ToString());
        }
    }

    [Fact]
    public void Finish_cannot_target_a_non_terminal_or_cancel_or_skip_state()
    {
        var run = InState(RunState.Running);

        Assert.True(run.Finish(RunState.Queued, null, Now).IsError);
        Assert.True(run.Finish(RunState.Cancelled, null, Now).IsError);
        Assert.True(run.Finish(RunState.Skipped, null, Now).IsError);
    }

    [Fact]
    public void Cancel_is_allowed_in_every_non_final_state_and_closes_the_open_step()
    {
        foreach (var state in All.Where(s => !s.IsFinal()))
        {
            var run = InState(state);
            Assert.False(run.Cancel("pedido", Now).IsError, state.ToString());
            Assert.Equal(RunState.Cancelled, run.State);
            Assert.Equal("pedido", run.Reason);
        }

        var running = InState(RunState.Running);
        running.BeginStep(Guid.NewGuid(), "a", null, Now);
        running.Cancel(null, Now);
        Assert.Equal(StepRunState.Cancelled, running.StepRuns.Single().State);
    }

    [Fact]
    public void Skip_only_from_scheduled()
    {
        var run = InState(RunState.Scheduled);
        Assert.False(run.Skip("execução anterior em andamento", Now).IsError);
        Assert.Equal(RunState.Skipped, run.State);

        foreach (var state in All.Where(s => s != RunState.Scheduled))
            Assert.True(InState(state).Skip("x", Now).IsError, state.ToString());
    }

    [Fact]
    public void Final_states_are_immutable()
    {
        foreach (var state in Finals)
        {
            var run = InState(state);

            Assert.True(run.Queue(Now).IsError, state.ToString());
            Assert.True(run.Start(Now).IsError, state.ToString());
            Assert.True(run.WaitUntil(Now, Now).IsError, state.ToString());
            Assert.True(run.RequestApproval(Guid.NewGuid(), "x", Now.AddHours(1), Now).IsError, state.ToString());
            Assert.True(run.Cancel("x", Now).IsError, state.ToString());
            Assert.True(run.Skip("x", Now).IsError, state.ToString());
            Assert.True(run.Finish(RunState.Failed, "x", Now).IsError, state.ToString());
            Assert.True(run.MarkInterrupted(true, Now).IsError, state.ToString());
            Assert.True(run.RequestCancellation("x").IsError, state.ToString());
            Assert.Equal(state, run.State);
        }
    }

    [Fact]
    public void Completed_to_running_reports_the_invalid_transition_and_keeps_the_state()
    {
        var run = InState(RunState.Completed);

        var result = run.Start(Now);

        Assert.True(result.IsError);
        Assert.Equal("Run.InvalidTransition", result.FirstError.Code);
        Assert.Equal(RunState.Completed, run.State);
    }

    [Fact]
    public void Start_only_from_queued()
    {
        foreach (var state in All.Where(s => s != RunState.Queued))
            Assert.True(InState(state).Start(Now).IsError, state.ToString());
    }

    [Fact]
    public void Wait_and_approval_only_from_running()
    {
        foreach (var state in All.Where(s => s != RunState.Running))
        {
            Assert.True(InState(state).WaitUntil(Now, Now).IsError, state.ToString());
            Assert.True(InState(state).RequestApproval(Guid.NewGuid(), "x", Now.AddHours(1), Now).IsError, state.ToString());
        }
    }

    [Fact]
    public void Interrupted_step_becomes_a_temporary_failure_and_returns_to_the_queue()
    {
        var run = InState(RunState.Running);
        run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now);

        Assert.False(run.MarkInterrupted(canRetry: true, Now).IsError);

        Assert.Equal(RunState.Queued, run.State);
        var step = run.StepRuns.Single();
        Assert.Equal(StepRunState.Failed, step.State);
        Assert.Equal(FailureKind.Interrupted, step.Failure!.Kind);
        Assert.True(step.Failure.CanRetry);
    }

    [Fact]
    public void Interrupted_without_attempts_left_fails_the_run()
    {
        var run = InState(RunState.Running);
        run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now);

        run.MarkInterrupted(canRetry: false, Now);

        Assert.Equal(RunState.Failed, run.State);
    }

    [Fact]
    public void Cancellation_request_on_a_running_run_is_remembered()
    {
        var run = InState(RunState.Running);

        Assert.False(run.RequestCancellation("substituída por nova execução").IsError);

        Assert.True(run.CancellationRequested);
        Assert.Equal(RunState.Running, run.State);
        run.Cancel(null, Now);
        Assert.Equal("substituída por nova execução", run.Reason);
    }

    [Fact]
    public void Partial_changes_accumulate_without_duplicates()
    {
        var run = InState(RunState.Running);
        run.AddPartialChanges(["a.cs", "branch noctua/x"]);
        run.AddPartialChanges(["a.cs", "b.cs"]);

        Assert.Equal(["a.cs", "branch noctua/x", "b.cs"], run.PartialChanges);
    }

    [Fact]
    public void Reused_outputs_come_from_successful_steps_only()
    {
        var source = InState(RunState.Running);
        var ok = source.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
        source.CompleteStep(ok.Id, StepRunState.Succeeded, new StepOutput("achei"), null, Now);
        var bad = source.BeginStep(Guid.NewGuid(), "plano", null, Now).Value;
        source.CompleteStep(bad.Id, StepRunState.Failed, null, new StepFailure(FailureKind.Configuration, "x"), Now);

        var rerun = NewRun();
        Assert.False(rerun.ReuseOutputsFrom(source, Now).IsError);

        var reused = Assert.Single(rerun.StepRuns);
        Assert.Equal(StepRunState.Reused, reused.State);
        Assert.Equal("pesquisa", reused.StepKey);
        Assert.Equal("achei", reused.Output!.Summary);
    }

    [Fact]
    public void Failure_streak_only_counts_runs_that_ran_to_the_end()
    {
        Assert.True(RunState.Failed.CountsForFailureStreak());
        Assert.True(RunState.Completed.CountsForFailureStreak());
        Assert.False(RunState.Cancelled.CountsForFailureStreak());
        Assert.False(RunState.Rejected.CountsForFailureStreak());
        Assert.False(RunState.Expired.CountsForFailureStreak());
        Assert.False(RunState.Skipped.CountsForFailureStreak());
    }
}
