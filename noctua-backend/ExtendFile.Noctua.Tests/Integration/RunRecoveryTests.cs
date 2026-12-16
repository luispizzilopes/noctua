using ExtendFile.Noctua.Application.Modules.Execution.Commands.RecoverInterruptedRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Recuperação ao iniciar (RN-L08): o "reinício" é uma segunda aplicação sobre a mesma pasta de dados.</summary>
public class RunRecoveryTests : IAsyncLifetime
{
    private RunEngineKit _first = null!;
    private RunEngineKit? _second;

    public async Task InitializeAsync() => _first = await CreateAsync();

    public Task DisposeAsync()
    {
        _second?.Dispose();
        _first.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Guid> StartRunAsync(string? name = null, object[]? steps = null)
    {
        var id = await _first.CreateAutomationAsync(name, steps);
        var run = await _first.SendAsync(new RunNowCommand(id, new RunAutomationRequest()));
        return run.Value.Id;
    }

    [Fact]
    public async Task Restart_during_a_step_marks_it_interrupted_and_requeues_the_run_for_another_attempt()
    {
        var runId = await StartRunAsync();
        _first.Executor.Hold("pesquisa");
        var advancing = Task.Run(() => _first.AdvanceAsync(runId));
        await _first.Executor.WaitForCallAsync("pesquisa");
        Assert.Equal(RunState.Running, await _first.StateOfAsync(runId));

        _second = await RestartAsync(_first, recovery: true);

        var recovered = await _second.GetRunAsync(runId);
        Assert.Equal(RunState.Queued, recovered.State);
        var interrupted = Assert.Single(recovered.Steps);
        Assert.Equal(StepRunState.Failed, interrupted.State);
        Assert.Equal(FailureKind.Interrupted, interrupted.Failure!.Kind);
        Assert.Equal(runId, Assert.Single(_second.Singleton<IRunQueue>().Snapshot()).RunId);

        // A nova tentativa roda na aplicação reiniciada e a execução termina.
        _first.Executor.Release("pesquisa");
        await advancing;
        await _second.DrainAsync();
        var finished = await _second.GetRunAsync(runId);
        Assert.Equal(RunState.Completed, finished.State);
        Assert.Contains(finished.Steps, s => s.StepKey == "pesquisa" && s.Attempt == 2 && s.State == StepRunState.Succeeded);
    }

    [Fact]
    public async Task Interrupted_step_without_attempts_left_fails_the_run()
    {
        var runId = await StartRunAsync(steps: [Step("pesquisa", maxRetries: 0)]);
        _first.Executor.Hold("pesquisa");
        var advancing = Task.Run(() => _first.AdvanceAsync(runId));
        await _first.Executor.WaitForCallAsync("pesquisa");

        _second = await RestartAsync(_first, recovery: true);

        var recovered = await _second.GetRunAsync(runId);
        Assert.Equal(RunState.Failed, recovered.State);
        Assert.Equal(FailureKind.Interrupted, recovered.Steps.Single().Failure!.Kind);
        Assert.Empty(_second.Singleton<IRunQueue>().Snapshot());
        _first.Executor.Release("pesquisa");
        await advancing;
    }

    [Fact]
    public async Task Queue_is_rebuilt_in_priority_order_and_waiting_runs_stay_waiting()
    {
        var normal = await _first.CreateAutomationAsync(steps: [Step("pesquisa")]);
        var high = await _first.CreateAutomationAsync(steps: [Step("pesquisa")], settings: new { priority = "High" });
        var parked = await _first.CreateAutomationAsync();
        _first.Resolver.WaitAfter = ("pesquisa", TimeSpan.FromHours(2));

        var normalRun = (await _first.SendAsync(new RunNowCommand(normal, new RunAutomationRequest()))).Value.Id;
        _first.Clock.Advance(TimeSpan.FromMinutes(1));
        var highRun = (await _first.SendAsync(new RunNowCommand(high, new RunAutomationRequest()))).Value.Id;
        var waitingRun = (await _first.SendAsync(new RunNowCommand(parked, new RunAutomationRequest()))).Value.Id;
        await _first.AdvanceAsync(waitingRun);
        _first.Singleton<IRunQueue>().Clear();

        _second = await RestartAsync(_first, recovery: true);

        Assert.Equal([highRun, normalRun], _second.Singleton<IRunQueue>().Snapshot().Select(q => q.RunId));
        Assert.Equal(RunState.Waiting, await _second.StateOfAsync(waitingRun));
    }

    [Fact]
    public async Task Recovery_command_is_idempotent_when_nothing_was_interrupted()
    {
        var runId = await StartRunAsync();

        var result = await _first.SendAsync(new RecoverInterruptedRunsCommand());

        Assert.Equal(0, result.Value);
        Assert.Equal(RunState.Queued, await _first.StateOfAsync(runId));
        Assert.Single(_first.Singleton<IRunQueue>().Snapshot());
    }
}
