using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Orçamento diário por automação (RN-L05): execuções além do máximo são Puladas, uma vez avisadas por dia.</summary>
public class UsageBudgetTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private async Task<ExtendFile.Noctua.Application.Modules.Execution.Responses.RunResponse> RunNowAsync(Guid id)
        => (await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest()))).Value;

    private async Task<List<System.Text.Json.JsonElement>> BudgetNotificationsAsync()
    {
        var page = await ReadAsync(await _kit.Client.GetAsync("/api/v1/notifications?pageSize=100"));
        return page.GetProperty("items").EnumerateArray().Where(n => n.GetProperty("type").GetString() == "BudgetReached").ToList();
    }

    [Fact]
    public async Task Three_triggers_with_a_max_of_two_skip_the_third_and_warn_once()
    {
        var id = await _kit.CreateAutomationAsync(
            steps: [Step("pesquisa")], settings: new { maxRunsPerDay = 2, overlapPolicy = "Queue" });

        var first = await RunNowAsync(id);
        var second = await RunNowAsync(id);
        var third = await RunNowAsync(id);
        var fourth = await RunNowAsync(id);

        Assert.Equal([RunState.Queued, RunState.Queued, RunState.Skipped, RunState.Skipped], [first.State, second.State, third.State, fourth.State]);
        Assert.Equal(RunErrors.BudgetReason, third.Reason);
        Assert.Single(await BudgetNotificationsAsync());
    }

    [Fact]
    public async Task Tests_and_skipped_runs_do_not_count_toward_the_daily_max()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")], settings: new { maxRunsPerDay = 1, overlapPolicy = "Queue" });
        var draft = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")], triggers: [], activate: false, settings: new { maxRunsPerDay = 1 });

        await _kit.SendAsync(new RunTestCommand(draft, new RunAutomationRequest()));
        await _kit.SendAsync(new RunTestCommand(draft, new RunAutomationRequest()));

        Assert.Equal(RunState.Queued, (await RunNowAsync(id)).State);
        Assert.Equal(RunState.Skipped, (await RunNowAsync(id)).State);
    }

    [Fact]
    public async Task The_budget_resets_on_the_next_day_and_warns_again()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")], settings: new { maxRunsPerDay = 1, overlapPolicy = "Queue" });

        await RunNowAsync(id);
        Assert.Equal(RunState.Skipped, (await RunNowAsync(id)).State);

        _kit.Clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal(RunState.Queued, (await RunNowAsync(id)).State);
        Assert.Equal(RunState.Skipped, (await RunNowAsync(id)).State);
        Assert.Equal(2, (await BudgetNotificationsAsync()).Count);
    }

    [Fact]
    public async Task Without_a_budget_nothing_is_skipped()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")], settings: new { overlapPolicy = "Queue" });

        for (var i = 0; i < 4; i++)
            Assert.Equal(RunState.Queued, (await RunNowAsync(id)).State);
        Assert.Empty(await BudgetNotificationsAsync());
    }
}
