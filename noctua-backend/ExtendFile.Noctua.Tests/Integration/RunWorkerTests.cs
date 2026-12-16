using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>O RunWorkerJob de verdade: limite de execuções simultâneas e um escritor por espaço de trabalho (RN-L01, RN-L02).</summary>
public class RunWorkerTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync(worker: true);

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Guid> RunAsync(string stepKey, Guid? workspaceId = null, string type = "Free")
    {
        var automation = await _kit.CreateAutomationAsync(steps: [Step(stepKey, type: type, workspaceId: workspaceId)]);
        var result = await _kit.SendAsync(new RunNowCommand(automation, new RunAutomationRequest()));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value.Id;
    }

    private static async Task SettleAsync() => await Task.Delay(400);

    private async Task AssertCompletedAsync(params Guid[] runs)
    {
        foreach (var run in runs)
        {
            Assert.True(await ClaudeTestKit.WaitUntilAsync(() => _kit.StateOfAsync(run).Result == RunState.Completed), $"execução {run} não terminou");
        }
    }

    [Fact]
    public async Task With_a_limit_of_two_the_third_run_waits_in_the_queue_for_a_free_slot()
    {
        foreach (var key in new[] { "a1", "a2", "a3" })
            _kit.Executor.Hold(key);

        var first = await RunAsync("a1");
        var second = await RunAsync("a2");
        var third = await RunAsync("a3");
        Assert.True(await _kit.Executor.WaitForCallAsync("a1"));
        Assert.True(await _kit.Executor.WaitForCallAsync("a2"));
        await SettleAsync();

        Assert.Equal(2, _kit.Executor.Running);
        Assert.Equal(["a1", "a2"], _kit.Executor.CalledKeys.Order());
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(third));

        _kit.Executor.Release("a1");
        Assert.True(await _kit.Executor.WaitForCallAsync("a3"));
        _kit.Executor.Release("a2");
        _kit.Executor.Release("a3");
        await AssertCompletedAsync(first, second, third);
        Assert.Equal(2, _kit.Executor.MaxConcurrent);
    }

    [Fact]
    public async Task A_new_limit_applies_without_restarting_the_worker()
    {
        await _kit.SetLimitsAsync(maxConcurrentRuns: 1);
        _kit.Executor.Hold("b1");
        _kit.Executor.Hold("b2");

        await RunAsync("b1");
        var second = await RunAsync("b2");
        Assert.True(await _kit.Executor.WaitForCallAsync("b1"));
        await SettleAsync();

        Assert.Equal(1, _kit.Executor.Running);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(second));

        await _kit.SetLimitsAsync(maxConcurrentRuns: 2);
        Assert.True(await _kit.Executor.WaitForCallAsync("b2"));
        _kit.Executor.Release("b1");
        _kit.Executor.Release("b2");
    }

    [Fact]
    public async Task Two_runs_on_the_same_workspace_never_overlap_even_with_a_free_slot()
    {
        var workspace = await _kit.CreateWorkspaceAsync();
        _kit.Executor.Hold("w1");
        _kit.Executor.Hold("w2");
        _kit.Executor.Hold("livre");

        var writerA = await RunAsync("w1", workspace, "Files");
        var writerB = await RunAsync("w2", workspace, "Files");
        var other = await RunAsync("livre");
        Assert.True(await _kit.Executor.WaitForCallAsync("w1"));
        Assert.True(await _kit.Executor.WaitForCallAsync("livre"));
        await SettleAsync();

        // Há vaga (limite 2 e uma livre), mas B espera pelo espaço de A; a execução livre passou à frente.
        Assert.DoesNotContain("w2", _kit.Executor.CalledKeys);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(writerB));
        Assert.Equal(RunState.Running, await _kit.StateOfAsync(writerA));

        _kit.Executor.Release("w1");
        Assert.True(await _kit.Executor.WaitForCallAsync("w2"));
        _kit.Executor.Release("w2");
        _kit.Executor.Release("livre");
        await AssertCompletedAsync(writerA, writerB, other);
    }

    [Fact]
    public async Task Runs_of_the_same_automation_never_run_at_the_same_time()
    {
        var automation = await _kit.CreateAutomationAsync(
            steps: [Step("s1")], settings: new { overlapPolicy = "Queue" });
        _kit.Executor.Hold("s1");

        var first = (await _kit.SendAsync(new RunNowCommand(automation, new RunAutomationRequest()))).Value.Id;
        var second = (await _kit.SendAsync(new RunNowCommand(automation, new RunAutomationRequest()))).Value.Id;
        Assert.True(await _kit.Executor.WaitForCallAsync("s1"));
        await SettleAsync();

        Assert.Equal(1, _kit.Executor.Running);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(second));

        _kit.Executor.Release("s1");
        await AssertCompletedAsync(first, second);
        Assert.Equal(1, _kit.Executor.MaxConcurrent);
    }
}
