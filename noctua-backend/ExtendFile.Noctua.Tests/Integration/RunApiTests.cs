using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.SignalR.Client;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>RunController, histórico com filtros, status da instância e eventos em tempo real.</summary>
public class RunApiTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private async Task<JsonElement> RunNowAsync(Guid automationId, object? body = null)
        => await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{automationId}/run-now", body ?? new { }));

    private async Task<JsonElement> ListAsync(string query = "")
        => await ReadAsync(await _kit.Client.GetAsync("/api/v1/runs" + query));

    private static Guid IdOf(JsonElement element) => element.GetProperty("id").GetGuid();

    [Fact]
    public async Task Run_now_returns_the_queued_run_and_get_returns_its_detail()
    {
        var automation = await _kit.CreateAutomationAsync(
            steps: [Step("pesquisa", "Pesquise {app}.")], variables: [new { name = "app", defaultValue = "Kerdos" }]);

        var run = await RunNowAsync(automation, new { variables = new { app = "Kerdos Mobile" } });
        var detail = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{IdOf(run)}"));

        Assert.Equal("Queued", detail.GetProperty("state").GetString());
        Assert.Equal("Manual", detail.GetProperty("trigger").GetString());
        Assert.Equal(1, detail.GetProperty("automationVersion").GetInt32());
        Assert.False(detail.GetProperty("isTest").GetBoolean());
        Assert.Equal("Kerdos Mobile", detail.GetProperty("variables").GetProperty("app").GetString());
        Assert.Equal(automation, detail.GetProperty("automationId").GetGuid());
        Assert.Equal(0, detail.GetProperty("steps").GetArrayLength());
    }

    [Fact]
    public async Task Test_endpoint_runs_a_draft_without_triggers_and_cancel_ends_it()
    {
        var draft = await _kit.CreateAutomationAsync(triggers: [], activate: false);

        var run = await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{draft}/test", new { }));
        Assert.True(run.GetProperty("isTest").GetBoolean());

        var cancelled = await ReadAsync(await _kit.Client.PostAsync($"/api/v1/runs/{IdOf(run)}/cancel", null));
        Assert.Equal("Cancelled", cancelled.GetProperty("state").GetString());
        Assert.Equal("Draft", await _kit.AutomationStatusAsync(draft));
    }

    [Fact]
    public async Task Rerun_endpoint_creates_a_linked_run()
    {
        var automation = await _kit.CreateAutomationAsync();
        var run = await RunNowAsync(automation);
        await _kit.AdvanceAsync(IdOf(run));
        await _kit.AdvanceAsync(IdOf(run));

        var rerun = await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{IdOf(run)}/rerun", new { fromFailedStep = false }));

        Assert.Equal("Rerun", rerun.GetProperty("trigger").GetString());
        Assert.Equal(IdOf(run), rerun.GetProperty("rerunOfId").GetGuid());
    }

    [Fact]
    public async Task Errors_use_problem_details_with_the_right_status()
    {
        var draft = await _kit.CreateAutomationAsync(activate: false);

        await (await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{draft}/run-now", new { }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Run.AutomationNotActive");
        await (await _kit.Client.GetAsync($"/api/v1/runs/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "Run.NotFound");
        await (await _kit.Client.PostAsync($"/api/v1/runs/{Guid.NewGuid()}/cancel", null)).AssertProblemAsync(HttpStatusCode.NotFound, "Run.NotFound");
        await (await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{Guid.NewGuid()}/run-now", new { }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
    }

    [Fact]
    public async Task Run_routes_require_the_access_token()
    {
        using var anonymous = _kit.Factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/runs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/v1/runs/{Guid.NewGuid()}/cancel", null)).StatusCode);
    }

    // ---------- 7.1 histórico

    [Fact]
    public async Task History_filters_by_automation_state_period_and_tag()
    {
        var kerdos = await _kit.CreateAutomationAsync(tags: ["kerdos"], steps: [Step("pesquisa")]);
        var other = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        _kit.Executor.Script("pesquisa", StepOutcome());

        var failed = IdOf(await RunNowAsync(kerdos));
        await _kit.AdvanceAsync(failed);
        var completed = IdOf(await RunNowAsync(other));
        await _kit.AdvanceAsync(completed);
        var queued = IdOf(await RunNowAsync(kerdos));

        Assert.Equal(3, (await ListAsync()).GetProperty("totalCount").GetInt32());
        Assert.Equal(new[] { failed, queued }.Order(), Ids(await ListAsync($"?automationId={kerdos}")).Order());
        Assert.Equal(new[] { failed }, Ids(await ListAsync("?state=Failed")));
        Assert.Equal(new[] { completed }, Ids(await ListAsync("?state=Completed")));
        Assert.Equal(new[] { failed, queued }.Order(), Ids(await ListAsync("?tag=kerdos")).Order());
        Assert.Equal(new[] { failed }, Ids(await ListAsync($"?automationId={kerdos}&state=Failed&tag=kerdos")));
        Assert.Empty(Ids(await ListAsync("?tag=outra")));

        Assert.Equal(3, Ids(await ListAsync("?from=2026-12-16T00:00:00Z&to=2026-12-17T00:00:00Z")).Count);
        Assert.Empty(Ids(await ListAsync("?from=2026-12-01T00:00:00Z&to=2026-12-16T00:30:00Z")));
        Assert.Empty(Ids(await ListAsync("?state=Failed&from=2026-12-17T00:00:00Z")));
    }

    [Fact]
    public async Task History_is_paginated_newest_first()
    {
        var automation = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")], settings: new { overlapPolicy = "Queue" });
        var created = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            _kit.Clock.Advance(TimeSpan.FromMinutes(1));
            created.Add(IdOf(await RunNowAsync(automation)));
        }

        var first = await ListAsync("?page=1&pageSize=2");
        var last = await ListAsync("?page=3&pageSize=2");

        Assert.Equal(5, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(3, first.GetProperty("totalPages").GetInt32());
        Assert.Equal(new[] { created[4], created[3] }, Ids(first));
        Assert.Equal(new[] { created[0] }, Ids(last));
    }

    private static List<Guid> Ids(JsonElement page) => page.GetProperty("items").EnumerateArray().Select(IdOf).ToList();

    private static ExtendFile.Noctua.Domain.Modules.Execution.Services.StepOutcome StepOutcome()
        => ExtendFile.Noctua.Domain.Modules.Execution.Services.StepOutcome.Failed(
            new ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects.StepFailure(FailureKind.Configuration, "erro"));

    // ---------- 7.3 status e tempo real

    [Fact]
    public async Task Instance_status_carries_the_queue_block()
    {
        var a = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        var b = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        await RunNowAsync(a);
        await RunNowAsync(b);

        var status = await ReadAsync(await _kit.Client.GetAsync("/api/v1/instance/status"));
        var queue = status.GetProperty("queue");

        Assert.Equal(0, queue.GetProperty("running").GetInt32());
        Assert.Equal(2, queue.GetProperty("queued").GetInt32());
        Assert.Equal(0, queue.GetProperty("waiting").GetInt32());
        Assert.Equal(2, queue.GetProperty("maxConcurrentRuns").GetInt32());
        Assert.Equal(JsonValueKind.Null, queue.GetProperty("pausedUntilUtc").ValueKind);
        Assert.Equal(2, (await ReadAsync(await _kit.Client.GetAsync("/api/v1/runs/queue"))).GetProperty("queued").GetInt32());
    }

    [Fact]
    public async Task Hub_receives_run_state_changes_and_the_queue_status_as_a_run_progresses()
    {
        var automation = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        await using var hub = HubClient.Build(_kit.Factory, _kit.Token);
        var states = new List<(Guid RunId, string To)>();
        var queueStatuses = new List<JsonElement>();
        hub.On<JsonElement>("RunStateChanged", payload =>
        {
            lock (states)
                states.Add((payload.GetProperty("runId").GetGuid(), payload.GetProperty("to").GetString()!));
        });
        hub.On<JsonElement>("QueueStatusChanged", payload =>
        {
            lock (queueStatuses)
                queueStatuses.Add(payload.Clone());
        });
        await hub.StartAsync();

        var run = IdOf(await RunNowAsync(automation));
        await _kit.AdvanceAsync(run);

        Assert.True(await ClaudeTestKit.WaitUntilAsync(() => { lock (states) return states.Any(s => s.To == "Completed"); }));
        List<string> seen;
        lock (states)
            seen = states.Where(s => s.RunId == run).Select(s => s.To).ToList();
        Assert.Equal(new[] { "Scheduled", "Queued", "Running", "Completed" }, seen.Distinct());

        // O status da fila sai depois do evento do run (o handler consulta o banco antes de publicá-lo): espera o último chegar.
        Assert.True(await ClaudeTestKit.WaitUntilAsync(() =>
        {
            lock (queueStatuses)
                return queueStatuses.Count > 0 && queueStatuses[^1].GetProperty("running").GetInt32() == 0;
        }));

        lock (queueStatuses)
        {
            Assert.Contains(queueStatuses, q => q.GetProperty("running").GetInt32() == 1);
            Assert.Contains(queueStatuses, q => q.GetProperty("queued").GetInt32() == 1);
            Assert.All(queueStatuses, q => Assert.Equal(2, q.GetProperty("maxConcurrentRuns").GetInt32()));
            Assert.Equal(0, queueStatuses[^1].GetProperty("running").GetInt32());
        }
    }
}
