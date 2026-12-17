using ExtendFile.Noctua.Application.Modules.DataRetention;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Painel inicial, consumo, retenção e o alerta de disponibilidade (RN-L06, RN-L07, RN-E11, RN-N05).</summary>
public class DashboardAndRetentionTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Guid> FinishedRunAsync(Guid automationId)
    {
        var run = (await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest()))).Value;
        await _kit.AdvanceAsync(run.Id);
        return run.Id;
    }

    [Fact]
    public async Task The_dashboard_shows_finished_runs_next_runs_and_the_availability_alert()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")], triggers: [new { schedule = new { type = "Manual" } }]);
        await FinishedRunAsync(id);

        var dashboard = await ReadAsync(await _kit.Client.GetAsync("/api/v1/dashboard"));

        Assert.Contains(dashboard.GetProperty("last24h").EnumerateArray(), s => s.GetProperty("state").GetString() == "Completed");
        Assert.Empty(dashboard.GetProperty("pendingApprovals").EnumerateArray());
        var availability = dashboard.GetProperty("availability");
        Assert.False(availability.GetProperty("startsWithSystem").GetBoolean());
        Assert.NotNull(availability.GetProperty("warning").GetString());

        _kit.ServiceDetector.Registered = true;
        var registered = (await ReadAsync(await _kit.Client.GetAsync("/api/v1/dashboard"))).GetProperty("availability");
        Assert.True(registered.GetProperty("startsWithSystem").GetBoolean());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, registered.GetProperty("warning").ValueKind);
    }

    [Fact]
    public async Task Usage_accepts_only_7_or_30_days_and_counts_runs_by_automation()
    {
        var id = await _kit.CreateAutomationAsync("Consumo", steps: [Step("pesquisa")]);
        await FinishedRunAsync(id);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await _kit.Client.GetAsync("/api/v1/dashboard/usage?days=10")).StatusCode);
        var usage = await ReadAsync(await _kit.Client.GetAsync("/api/v1/dashboard/usage?days=7"));

        Assert.Equal(1, usage.GetProperty("total").GetProperty("runs").GetInt32());
        var automation = Assert.Single(usage.GetProperty("byAutomation").EnumerateArray());
        Assert.Equal("Consumo", automation.GetProperty("automationName").GetString());
    }

    [Fact]
    public async Task Retention_purges_old_final_runs_once_and_the_log_answers_410()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        var oldRun = await FinishedRunAsync(id);
        _kit.Clock.Advance(TimeSpan.FromDays(100));
        var newRun = await FinishedRunAsync(id);

        var first = (await _kit.SendAsync(new CleanupRetentionCommand())).Value;
        var second = (await _kit.SendAsync(new CleanupRetentionCommand())).Value;

        Assert.Equal(1, first.RunsPurged);
        Assert.Equal(0, second.RunsPurged);
        Assert.Equal(System.Net.HttpStatusCode.Gone, (await _kit.Client.GetAsync($"/api/v1/runs/{oldRun}/log")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK, (await _kit.Client.GetAsync($"/api/v1/runs/{newRun}/log")).StatusCode);
        Assert.Equal(RunState.Completed, await _kit.StateOfAsync(oldRun));
    }

    [Fact]
    public async Task Retention_never_touches_runs_that_have_not_finished()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        var run = (await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest()))).Value;
        _kit.Clock.Advance(TimeSpan.FromDays(400));

        var result = (await _kit.SendAsync(new CleanupRetentionCommand())).Value;

        Assert.Equal(0, result.RunsPurged);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(run.Id));
    }

    [Fact]
    public async Task Retention_removes_leftover_folders_of_finished_runs_and_keeps_running_ones()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        var finished = await FinishedRunAsync(id);
        var queued = (await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest()))).Value.Id;
        var paths = _kit.Singleton<NoctuaPaths>();
        Directory.CreateDirectory(Path.Combine(paths.Tmp, finished.ToString("N")));
        Directory.CreateDirectory(Path.Combine(paths.Tmp, queued.ToString("N")));

        var result = (await _kit.SendAsync(new CleanupRetentionCommand())).Value;

        Assert.Equal(1, result.LeftoversRemoved);
        Assert.False(Directory.Exists(Path.Combine(paths.Tmp, finished.ToString("N"))));
        Assert.True(Directory.Exists(Path.Combine(paths.Tmp, queued.ToString("N"))));
    }
}
