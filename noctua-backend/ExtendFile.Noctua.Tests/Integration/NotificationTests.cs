using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.EnqueueDueRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Notification.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Notification.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Das notificações geradas pelos eventos do motor à central, às ações, ao silêncio e aos alertas locais (RN-N01 a RN-N11).</summary>
public class NotificationTests : IAsyncLifetime
{
    private static DateTime U(int day, int hour, int minute = 0, int second = 0) => new(2026, 12, day, hour, minute, second, DateTimeKind.Utc);

    private RunEngineKit _kit = null!;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await SetSettingsAsync();
        _kit.Clock.Set(U(16, 12));
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private async Task SetSettingsAsync(
        int failuresToSuspend = 5, bool quiet = false, string quietStart = "23:00", string quietEnd = "07:00", bool osAlerts = false,
        bool digest = false, string digestTime = "08:00", object? digestDestination = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["timeZoneId"] = "UTC",
            ["limits"] = new { minIntervalMinutes = 5, maxConcurrentRuns = 2, maxRetries = 3, failuresToSuspend, maxItemsPerRepeat = 20, maxRedoCount = 3, approvalDeadlineHours = 24 },
            ["retention"] = new { logDays = 90, notificationDays = 30 },
            ["quietHours"] = new { enabled = quiet, start = quietStart, end = quietEnd },
            ["dailyDigest"] = digestDestination is null
                ? new { enabled = digest, time = digestTime, destinationKind = (string?)null, destinationId = (Guid?)null }
                : digestDestination,
            ["osAlerts"] = osAlerts
        };
        await ReadAsync(await _kit.Client.PutAsJsonAsync("/api/v1/settings", body));
    }

    private static Dictionary<string, object?> With(Dictionary<string, object?> step, string key, object? value)
    {
        step[key] = value;
        return step;
    }

    private async Task<Guid> RunAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(created.IsError, created.IsError ? created.FirstError.Description : "");
        return created.Value.Id;
    }

    private async Task<RunResponse> FinishAsync(Guid runId)
    {
        RunResponse run = null!;
        for (var guard = 0; guard < 20; guard++)
        {
            run = await _kit.AdvanceAsync(runId);
            if (run.State is not (RunState.Queued or RunState.Running))
                return run;
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        return run;
    }

    private async Task<List<JsonElement>> NotificationsAsync(string query = "")
    {
        var page = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/notifications?pageSize=100{query}"));
        return page.GetProperty("items").EnumerateArray().ToList();
    }

    private static string TypeOf(JsonElement n) => n.GetProperty("type").GetString()!;

    private async Task<List<JsonElement>> OfTypeAsync(NotificationType type)
        => (await NotificationsAsync()).Where(n => TypeOf(n) == type.ToString()).ToList();

    private async Task<int> UnreadAsync() => (await ReadAsync(await _kit.Client.GetAsync("/api/v1/notifications/unread-count"))).GetProperty("unread").GetInt32();

    private Task<Guid> ApprovalAutomationAsync(string name = "Novas features")
        => _kit.CreateAutomationAsync(name, steps: [With(Step("pesquisa"), "links", new object[] { new { to = "plano", requiresApproval = true } }), Step("plano")]);

    private static StepOutcome Ok(string summary = "ok", StepRunDetails? details = null) => StepOutcome.Succeeded(new StepOutput(summary), details);
    private static StepOutcome Failure() => StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou"));

    // ---------- 2.2 cada evento gera o tipo certo

    [Fact]
    public async Task A_failed_run_creates_a_high_priority_failure_notification_with_the_run_log_shortcut()
    {
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Pesquisa diária", steps: [Step("pesquisa", maxRetries: 0)]);
        var runId = await RunAsync(id);

        await FinishAsync(runId);

        var failed = Assert.Single(await OfTypeAsync(NotificationType.RunFailed));
        Assert.Equal(("High", "Execução falhou"), (failed.GetProperty("priority").GetString(), failed.GetProperty("title").GetString()));
        Assert.Equal((id, "Pesquisa diária", runId), (failed.GetProperty("automationId").GetGuid(), failed.GetProperty("automationName").GetString(), failed.GetProperty("runId").GetGuid()));
        Assert.Equal(("RunLog", runId), (failed.GetProperty("linkKind").GetString(), failed.GetProperty("linkTargetId").GetGuid()));
        Assert.Equal(["Rerun"], failed.GetProperty("actions").EnumerateArray().Select(a => a.GetString()));
        Assert.Contains("quebrou", failed.GetProperty("message").GetString());
    }

    [Fact]
    public async Task A_pending_approval_creates_a_notification_with_approve_and_reject()
    {
        var id = await ApprovalAutomationAsync();
        var runId = await RunAsync(id);

        await _kit.AdvanceAsync(runId);

        var pending = Assert.Single(await OfTypeAsync(NotificationType.ApprovalPending));
        Assert.Equal("High", pending.GetProperty("priority").GetString());
        Assert.Equal(["Approve", "Reject"], pending.GetProperty("actions").EnumerateArray().Select(a => a.GetString()));
        Assert.Equal(("Run", runId), (pending.GetProperty("linkKind").GetString(), pending.GetProperty("linkTargetId").GetGuid()));
    }

    [Fact]
    public async Task Completed_and_completed_without_action_are_off_by_default_and_arrive_when_turned_on()
    {
        var quiet = await _kit.CreateAutomationAsync("Silenciosa", steps: [Step("pesquisa")]);
        await FinishAsync(await RunAsync(quiet));
        Assert.Empty(await NotificationsAsync());

        var loud = await _kit.CreateAutomationAsync("Barulhenta", steps: [Step("pesquisa")]);
        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{loud}/notification-preferences",
            new { preferences = new Dictionary<string, bool> { ["RunCompleted"] = true } }));
        await FinishAsync(await RunAsync(loud));

        var completed = Assert.Single(await NotificationsAsync());
        Assert.Equal(("RunCompleted", "Low", "Execução concluída"), (TypeOf(completed), completed.GetProperty("priority").GetString(), completed.GetProperty("title").GetString()));
        Assert.False(completed.GetProperty("alert").GetBoolean());
    }

    [Fact]
    public async Task Completed_without_action_has_its_own_type()
    {
        var step = With(With(Step("pesquisa"), "returnFields", new object[] { new { name = "achou", type = "Boolean" } }), "links",
            new object[] { new { to = "plano", condition = new { kind = "Field", field = "achou", @operator = "Equals", value = "true" } } });
        var id = await _kit.CreateAutomationAsync("Sem ação", steps: [step, Step("plano")]);
        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{id}/notification-preferences",
            new { preferences = new Dictionary<string, bool> { ["RunCompletedWithoutAction"] = true } }));
        _kit.Executor.Script("pesquisa", StepOutcome.Succeeded(new StepOutput("nada", """{"achou":false}""")));

        await FinishAsync(await RunAsync(id));

        Assert.Equal("RunCompletedWithoutAction", TypeOf(Assert.Single(await NotificationsAsync())));
    }

    [Fact]
    public async Task A_test_run_never_notifies_about_its_end()
    {
        var id = await _kit.CreateAutomationAsync("Rascunho", steps: [Step("pesquisa", maxRetries: 0)], activate: false);
        _kit.Executor.Script("pesquisa", Failure());
        var test = await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest.RunTestCommand(id, new RunAutomationRequest()));

        await FinishAsync(test.Value.Id);

        Assert.Empty(await NotificationsAsync());
    }

    [Fact]
    public async Task Failures_in_a_row_suspend_the_automation_and_notify_with_reactivate()
    {
        await SetSettingsAsync(failuresToSuspend: 1);
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Frágil", steps: [Step("pesquisa", maxRetries: 0)]);

        await FinishAsync(await RunAsync(id));

        var suspended = Assert.Single(await OfTypeAsync(NotificationType.AutomationSuspended));
        Assert.Equal("High", suspended.GetProperty("priority").GetString());
        Assert.Contains("Reactivate", suspended.GetProperty("actions").EnumerateArray().Select(a => a.GetString()));
        Assert.Equal(("Automation", id), (suspended.GetProperty("linkKind").GetString(), suspended.GetProperty("linkTargetId").GetGuid()));
        Assert.Single(await OfTypeAsync(NotificationType.RunFailed));
    }

    [Fact]
    public async Task The_usage_limit_creates_a_high_priority_notification_with_the_release_time()
    {
        _kit.Executor.Script("pesquisa", StepOutcome.Failed(new StepFailure(FailureKind.UsageLimit, "limite", U(16, 15))));
        var id = await _kit.CreateAutomationAsync("Pesada", steps: [Step("pesquisa")]);

        await _kit.AdvanceAsync(await RunAsync(id));

        var limit = Assert.Single(await OfTypeAsync(NotificationType.UsageLimitReached));
        Assert.Equal("High", limit.GetProperty("priority").GetString());
        Assert.Contains("15:00", limit.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Blocked_actions_a_model_swap_and_a_pull_request_create_medium_priority_notifications()
    {
        var details = new StepRunDetails(
            EffectiveModel: "sonnet", SwitchedFromModel: "opus", BlockedActions: [new BlockedAction("WebSearch", "novidades")],
            Artifacts: new StepArtifacts([], [], "noctua/x", "https://github.com/acme/kerdos/pull/42"));
        _kit.Executor.Script("pesquisa", Ok("feito", details));
        var id = await _kit.CreateAutomationAsync("Código", steps: [Step("pesquisa")]);

        await _kit.AdvanceAsync(await RunAsync(id));

        var blocked = Assert.Single(await OfTypeAsync(NotificationType.ActionBlocked));
        var model = Assert.Single(await OfTypeAsync(NotificationType.ModelUnavailable));
        var pr = Assert.Single(await OfTypeAsync(NotificationType.PullRequestOpened));
        Assert.All(new[] { blocked, model, pr }, n => Assert.Equal("Medium", n.GetProperty("priority").GetString()));
        Assert.Contains("opus", model.GetProperty("message").GetString());
        Assert.Contains("https://github.com/acme/kerdos/pull/42", pr.GetProperty("message").GetString());
        Assert.Contains("GrantPermission", blocked.GetProperty("actions").EnumerateArray().Select(a => a.GetString()));
    }

    [Fact]
    public async Task Three_missed_occurrences_in_a_row_create_the_missed_runs_notification()
    {
        var triggers = new object[] { new { schedule = new { type = "FixedTimes", times = new[] { "03:00" } } } };
        _kit.Clock.Set(U(16, 0));   // ativada antes do primeiro horário: as três madrugadas seguintes são perdidas
        var id = await _kit.CreateAutomationAsync("Madrugada", steps: [Step("pesquisa")], triggers: triggers, settings: new { missedRunPolicy = "Ignore" });

        foreach (var day in new[] { 16, 17, 18 })
        {
            _kit.Clock.Set(U(day, 8));
            await _kit.SendAsync(new EnqueueDueRunsCommand());
        }

        var missed = Assert.Single(await OfTypeAsync(NotificationType.MissedRuns));
        Assert.Equal(("Medium", id), (missed.GetProperty("priority").GetString(), missed.GetProperty("automationId").GetGuid()));
        Assert.Contains("RunNow", missed.GetProperty("actions").EnumerateArray().Select(a => a.GetString()));
    }

    [Fact]
    public async Task An_approval_that_expires_in_an_hour_creates_a_medium_notification_once()
    {
        var id = await ApprovalAutomationAsync();
        await _kit.AdvanceAsync(await RunAsync(id));
        _kit.Clock.Advance(TimeSpan.FromHours(23));

        await _kit.SendAsync(new ExpireApprovalsCommand());
        await _kit.SendAsync(new ExpireApprovalsCommand());

        var expiring = Assert.Single(await OfTypeAsync(NotificationType.ApprovalExpiring));
        Assert.Equal("Medium", expiring.GetProperty("priority").GetString());
    }

    [Fact]
    public async Task The_budget_type_goes_through_the_same_publisher_with_its_own_rules()
    {
        var id = await _kit.CreateAutomationAsync("Cara", steps: [Step("pesquisa")]);

        await _kit.WithScopeAsync(async sp =>
        {
            await sp.GetRequiredService<NotificationPublisher>().PublishAsync(
                new NotificationDraft(NotificationType.BudgetReached, "Orçamento atingido", "US$ 50 no mês.", id, "Cara", null));
            return 0;
        });

        var budget = Assert.Single(await NotificationsAsync());
        Assert.Equal(("BudgetReached", "Low", false), (TypeOf(budget), budget.GetProperty("priority").GetString(), budget.GetProperty("alert").GetBoolean()));
    }

    // ---------- 1.2 preferências

    [Fact]
    public async Task A_type_turned_off_for_the_automation_creates_nothing()
    {
        var details = new StepRunDetails(Artifacts: new StepArtifacts([], [], "noctua/x", "https://github.com/acme/kerdos/pull/1"));
        _kit.Executor.Script("pesquisa", Ok("a", details), Ok("b", details));
        var id = await _kit.CreateAutomationAsync("Com PR", steps: [Step("pesquisa")]);

        await _kit.AdvanceAsync(await RunAsync(id));
        Assert.Single(await OfTypeAsync(NotificationType.PullRequestOpened));

        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{id}/notification-preferences",
            new { preferences = new Dictionary<string, bool> { ["PullRequestOpened"] = false } }));
        _kit.Clock.Advance(TimeSpan.FromHours(2));
        await _kit.AdvanceAsync(await RunAsync(id));

        Assert.Single(await OfTypeAsync(NotificationType.PullRequestOpened));
    }

    [Fact]
    public async Task Turning_off_a_high_priority_type_is_400_saying_it_can_only_be_muted()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);

        var response = await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{id}/notification-preferences",
            new { preferences = new Dictionary<string, bool> { ["RunFailed"] = false } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("só é possível silenciar", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_preferences_list_the_thirteen_types_with_priority_and_what_can_be_turned_off()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{id}/notification-preferences",
            new { preferences = new Dictionary<string, bool> { ["PullRequestOpened"] = false, ["RunCompleted"] = true } }));

        var settings = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/automations/{id}/notification-preferences"));

        var preferences = settings.GetProperty("preferences").EnumerateArray().ToDictionary(p => p.GetProperty("type").GetString()!);
        Assert.Equal(13, preferences.Count);
        Assert.False(preferences["PullRequestOpened"].GetProperty("enabled").GetBoolean());
        Assert.True(preferences["RunCompleted"].GetProperty("enabled").GetBoolean());
        Assert.False(preferences["RunFailed"].GetProperty("configurable").GetBoolean());
        Assert.True(preferences["ActionBlocked"].GetProperty("configurable").GetBoolean());
        Assert.False(settings.GetProperty("muted").GetBoolean());
    }

    [Fact]
    public async Task Preferences_of_an_unknown_automation_are_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _kit.Client.GetAsync($"/api/v1/automations/{Guid.NewGuid()}/notification-preferences")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{Guid.NewGuid()}/notifications/mute", new { mode = "OneHour" })).StatusCode);
    }

    // ---------- 2.1 agrupamento

    private StepRunDetails Blocked(string target) => new(BlockedActions: [new BlockedAction("WebSearch", target)]);

    [Fact]
    public async Task Three_blocked_actions_in_twenty_minutes_become_one_notification_with_count_three()
    {
        _kit.Executor.Script("pesquisa", Ok("a", Blocked("a")), Ok("b", Blocked("b")), Ok("c", Blocked("c")));
        var id = await _kit.CreateAutomationAsync("Bloqueada", steps: [Step("pesquisa")], settings: new { overlapPolicy = "Queue" });

        for (var i = 0; i < 3; i++)
        {
            await _kit.AdvanceAsync(await RunAsync(id));
            _kit.Clock.Advance(TimeSpan.FromMinutes(9));
        }

        var blocked = Assert.Single(await OfTypeAsync(NotificationType.ActionBlocked));
        Assert.Equal(3, blocked.GetProperty("count").GetInt32());
        Assert.True(blocked.GetProperty("lastAtUtc").GetDateTime() > blocked.GetProperty("firstAtUtc").GetDateTime());
    }

    [Fact]
    public async Task An_event_after_the_hour_or_after_reading_starts_a_new_notification()
    {
        _kit.Executor.Script("pesquisa", Ok("a", Blocked("a")), Ok("b", Blocked("b")), Ok("c", Blocked("c")));
        var id = await _kit.CreateAutomationAsync("Bloqueada", steps: [Step("pesquisa")], settings: new { overlapPolicy = "Queue" });

        await _kit.AdvanceAsync(await RunAsync(id));
        _kit.Clock.Advance(TimeSpan.FromMinutes(61));
        await _kit.AdvanceAsync(await RunAsync(id));
        Assert.Equal(2, (await OfTypeAsync(NotificationType.ActionBlocked)).Count);

        var newest = (await OfTypeAsync(NotificationType.ActionBlocked))[0];
        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/notifications/{newest.GetProperty("id").GetGuid()}/read", null));
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        await _kit.AdvanceAsync(await RunAsync(id));

        Assert.Equal(3, (await OfTypeAsync(NotificationType.ActionBlocked)).Count);
    }

    [Fact]
    public async Task Different_automations_never_group_together()
    {
        _kit.Executor.Script("pesquisa", Ok("a", Blocked("a")), Ok("b", Blocked("b")));
        var first = await _kit.CreateAutomationAsync("Primeira", steps: [Step("pesquisa")]);
        var second = await _kit.CreateAutomationAsync("Segunda", steps: [Step("pesquisa")]);

        await _kit.AdvanceAsync(await RunAsync(first));
        await _kit.AdvanceAsync(await RunAsync(second));

        Assert.Equal(2, (await OfTypeAsync(NotificationType.ActionBlocked)).Count);
    }

    [Fact]
    public async Task Actionable_notifications_of_the_same_automation_stay_separate()
    {
        var id = await ApprovalAutomationAsync();
        await _kit.AdvanceAsync(await RunAsync(id));
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        var secondId = await ApprovalAutomationAsync("Outra");
        await _kit.AdvanceAsync(await RunAsync(secondId));

        Assert.Equal(2, (await OfTypeAsync(NotificationType.ApprovalPending)).Count);
    }

    // ---------- 2.3 resolução automática

    [Fact]
    public async Task Approving_from_the_kanban_card_resolves_the_approval_notification()
    {
        var (board, _) = await _kit.CreateBoardWithColumnsAsync("A fazer");
        var id = await _kit.CreateAutomationAsync("Com cartão", destination: new { kind = "Board", id = board }, steps:
            [With(Step("pesquisa"), "links", new object[] { new { to = "plano", requiresApproval = true } }), Step("plano")]);
        var runId = await RunAsync(id);
        await _kit.AdvanceAsync(runId);
        var pending = Assert.Single(await OfTypeAsync(NotificationType.ApprovalPending));
        Assert.Equal(["Approve", "Reject"], pending.GetProperty("actions").EnumerateArray().Select(a => a.GetString()));

        var cards = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/boards/{board}/cards?pageSize=100"));
        var cardId = cards.GetProperty("items").EnumerateArray().Single(c => c.GetProperty("runId").GetGuid() == runId).GetProperty("id").GetGuid();
        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/tasks/card/{cardId}/approve", new { }));

        var after = Assert.Single(await OfTypeAsync(NotificationType.ApprovalPending));
        Assert.True(after.GetProperty("resolved").GetBoolean());
        Assert.Empty(after.GetProperty("actions").EnumerateArray());
        Assert.True(after.GetProperty("read").GetBoolean());
    }

    [Fact]
    public async Task Rejecting_or_letting_the_approval_expire_also_resolves_it()
    {
        var first = await ApprovalAutomationAsync("Rejeitada");
        var firstRun = await RunAsync(first);
        await _kit.AdvanceAsync(firstRun);
        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{firstRun}/approval/reject", new { mode = "End" }));

        var second = await ApprovalAutomationAsync("Expirada");
        var secondRun = await RunAsync(second);
        await _kit.AdvanceAsync(secondRun);
        _kit.Clock.Advance(TimeSpan.FromHours(25));
        await _kit.SendAsync(new ExpireApprovalsCommand());

        var all = await OfTypeAsync(NotificationType.ApprovalPending);
        Assert.Equal(2, all.Count);
        Assert.All(all, n => Assert.True(n.GetProperty("resolved").GetBoolean()));
    }

    [Fact]
    public async Task Rerunning_the_failed_run_from_anywhere_resolves_the_failure_notification()
    {
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Pesquisa", steps: [Step("pesquisa", maxRetries: 0)]);
        var runId = await RunAsync(id);
        await FinishAsync(runId);
        Assert.False((await OfTypeAsync(NotificationType.RunFailed)).Single().GetProperty("resolved").GetBoolean());

        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/rerun", new { }));

        Assert.True((await OfTypeAsync(NotificationType.RunFailed)).Single().GetProperty("resolved").GetBoolean());
    }

    [Fact]
    public async Task Reactivating_the_automation_resolves_the_suspension_notification()
    {
        await SetSettingsAsync(failuresToSuspend: 1);
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Frágil", steps: [Step("pesquisa", maxRetries: 0)]);
        await FinishAsync(await RunAsync(id));
        Assert.False((await OfTypeAsync(NotificationType.AutomationSuspended)).Single().GetProperty("resolved").GetBoolean());

        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/automations/{id}/resume", null));

        Assert.True((await OfTypeAsync(NotificationType.AutomationSuspended)).Single().GetProperty("resolved").GetBoolean());
    }

    // ---------- 3.1 central

    [Fact]
    public async Task The_center_lists_newest_first_filters_by_priority_type_automation_and_read_and_counts_the_unread()
    {
        _kit.Executor.Script("pesquisa", Failure(), Ok("a", Blocked("a")));
        var first = await _kit.CreateAutomationAsync("Falha", steps: [Step("pesquisa", maxRetries: 0)]);
        var second = await _kit.CreateAutomationAsync("Bloqueio", steps: [Step("pesquisa")]);
        await FinishAsync(await RunAsync(first));
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        await _kit.AdvanceAsync(await RunAsync(second));

        var all = await NotificationsAsync();
        Assert.Equal(["ActionBlocked", "RunFailed"], all.Select(TypeOf));
        Assert.Equal(["RunFailed"], (await NotificationsAsync("&priority=High")).Select(TypeOf));
        Assert.Equal(["ActionBlocked"], (await NotificationsAsync("&type=ActionBlocked")).Select(TypeOf));
        Assert.Equal(["ActionBlocked"], (await NotificationsAsync($"&automationId={second}")).Select(TypeOf));
        Assert.Equal(2, await UnreadAsync());

        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/notifications/{all[0].GetProperty("id").GetGuid()}/read", null));

        Assert.Equal(1, await UnreadAsync());
        Assert.Equal(["RunFailed"], (await NotificationsAsync("&read=false")).Select(TypeOf));
        Assert.Equal(["ActionBlocked"], (await NotificationsAsync("&read=true")).Select(TypeOf));
    }

    [Fact]
    public async Task The_center_is_paginated()
    {
        _kit.Executor.Script("pesquisa", Failure(), Failure(), Failure());
        var id = await _kit.CreateAutomationAsync("Falha", steps: [Step("pesquisa", maxRetries: 0)], settings: new { overlapPolicy = "Queue" });
        for (var i = 0; i < 3; i++)
        {
            await FinishAsync(await RunAsync(id));
            _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        var page = await ReadAsync(await _kit.Client.GetAsync("/api/v1/notifications?page=2&pageSize=2"));

        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Single(page.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Marking_all_as_read_zeroes_the_counter_and_marking_an_unknown_one_is_404()
    {
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Falha", steps: [Step("pesquisa", maxRetries: 0)]);
        await FinishAsync(await RunAsync(id));
        Assert.Equal(1, await UnreadAsync());

        var result = await ReadAsync(await _kit.Client.PostAsync("/api/v1/notifications/read-all", null));

        Assert.Equal(0, result.GetProperty("unread").GetInt32());
        Assert.Equal(0, await UnreadAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await _kit.Client.PostAsync($"/api/v1/notifications/{Guid.NewGuid()}/read", null)).StatusCode);
    }

    // ---------- exclusão (RN-N13)

    [Fact]
    public async Task A_notification_can_be_deleted_alone_and_everything_can_be_cleared_with_the_hub_telling_the_screens()
    {
        var deleted = new List<JsonElement>();
        var arrived = new TaskCompletionSource();
        await using var hub = await ConnectAsync(h => h.On<JsonElement>("NotificationsDeleted", payload =>
        {
            lock (deleted)
                deleted.Add(payload);
            arrived.TrySetResult();
        }));
        _kit.Executor.Script("pesquisa", Failure(), Failure());
        var first = await _kit.CreateAutomationAsync("Falha 1", steps: [Step("pesquisa", maxRetries: 0)]);
        var second = await _kit.CreateAutomationAsync("Falha 2", steps: [Step("pesquisa", maxRetries: 0)]);
        await FinishAsync(await RunAsync(first));
        await FinishAsync(await RunAsync(second));
        var all = await NotificationsAsync();
        Assert.True(all.Count >= 2);
        Assert.Equal(all.Count, await UnreadAsync());

        // Uma só: some da lista, o contador cai e a tela conectada é avisada.
        var id = all[0].GetProperty("id").GetGuid();
        var one = await ReadAsync(await _kit.Client.DeleteAsync($"/api/v1/notifications/{id}"));
        Assert.Equal(all.Count - 1, one.GetProperty("unread").GetInt32());
        Assert.Equal(all.Count - 1, (await NotificationsAsync()).Count);
        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(10));
        lock (deleted)
        {
            Assert.False(deleted[0].GetProperty("all").GetBoolean());
            Assert.Equal(id, deleted[0].GetProperty("ids")[0].GetGuid());
        }
        Assert.Equal(HttpStatusCode.NotFound, (await _kit.Client.DeleteAsync($"/api/v1/notifications/{id}")).StatusCode);

        // Todas, mesmo as ainda não lidas; a automação e a execução não são tocadas.
        var cleared = await ReadAsync(await _kit.Client.DeleteAsync("/api/v1/notifications"));
        Assert.Equal(0, cleared.GetProperty("unread").GetInt32());
        Assert.Empty(await NotificationsAsync());
        Assert.Equal(0, await UnreadAsync());
        Assert.Equal(HttpStatusCode.OK, (await _kit.Client.GetAsync($"/api/v1/automations/{first}")).StatusCode);

        // Excluir de novo uma central vazia não é erro.
        Assert.Equal(HttpStatusCode.OK, (await _kit.Client.DeleteAsync("/api/v1/notifications")).StatusCode);
    }

    [Fact]
    public async Task Deleting_an_actionable_notification_leaves_the_pending_approval_alone()
    {
        var id = await ApprovalAutomationAsync();
        var runId = await RunAsync(id);
        await _kit.AdvanceAsync(runId);
        var pending = Assert.Single(await OfTypeAsync(NotificationType.ApprovalPending));

        (await _kit.Client.DeleteAsync($"/api/v1/notifications/{pending.GetProperty("id").GetGuid()}")).EnsureSuccessStatusCode();

        Assert.Empty(await OfTypeAsync(NotificationType.ApprovalPending));
        var approved = await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/approve", new { });
        Assert.True(approved.IsSuccessStatusCode);
    }

    // ---------- 3.2 ações

    private Task<HttpResponseMessage> ActAsync(JsonElement notification, string action, object? body = null)
        => _kit.Client.PostAsJsonAsync($"/api/v1/notifications/{notification.GetProperty("id").GetGuid()}/actions/{action}", body ?? new { });

    [Fact]
    public async Task Approving_from_the_notification_moves_the_run_and_resolves_it()
    {
        var id = await ApprovalAutomationAsync();
        var runId = await RunAsync(id);
        await _kit.AdvanceAsync(runId);
        var pending = Assert.Single(await OfTypeAsync(NotificationType.ApprovalPending));

        var acted = await ReadAsync(await ActAsync(pending, "Approve"));

        Assert.True(acted.GetProperty("resolved").GetBoolean());
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));
        Assert.Equal(HttpStatusCode.Conflict, (await ActAsync(pending, "Approve")).StatusCode);   // já resolvida
    }

    [Fact]
    public async Task Rejecting_from_the_notification_follows_the_same_rules_as_the_run_screen()
    {
        var id = await ApprovalAutomationAsync();
        var runId = await RunAsync(id);
        await _kit.AdvanceAsync(runId);
        var pending = Assert.Single(await OfTypeAsync(NotificationType.ApprovalPending));

        var withoutComment = await ActAsync(pending, "Reject", new { rejectMode = "Redo" });
        Assert.Equal(HttpStatusCode.BadRequest, withoutComment.StatusCode);
        Assert.Equal(RunState.AwaitingApproval, await _kit.StateOfAsync(runId));
        Assert.False((await OfTypeAsync(NotificationType.ApprovalPending)).Single().GetProperty("resolved").GetBoolean());

        await ReadAsync(await ActAsync(pending, "Reject", new { rejectMode = "End", comment = "fora do escopo" }));

        Assert.Equal(RunState.Rejected, await _kit.StateOfAsync(runId));
        Assert.True((await OfTypeAsync(NotificationType.ApprovalPending)).Single().GetProperty("resolved").GetBoolean());
    }

    [Fact]
    public async Task The_redo_limit_is_respected_when_rejecting_from_the_notification()
    {
        var id = await ApprovalAutomationAsync();
        var runId = await RunAsync(id);
        await _kit.AdvanceAsync(runId);

        for (var i = 0; i < 3; i++)
        {
            await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/reject", new { mode = "Redo", comment = $"rodada {i}" }));
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
            await _kit.AdvanceAsync(runId);
        }

        var latest = (await OfTypeAsync(NotificationType.ApprovalPending)).First(n => !n.GetProperty("resolved").GetBoolean());
        var fourth = await ActAsync(latest, "Reject", new { rejectMode = "Redo", comment = "mais uma" });

        Assert.Equal(HttpStatusCode.Conflict, fourth.StatusCode);
    }

    [Fact]
    public async Task Rerun_from_the_failure_notification_creates_a_new_run_and_resolves_it()
    {
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Pesquisa", steps: [Step("pesquisa", maxRetries: 0)]);
        var runId = await RunAsync(id);
        await FinishAsync(runId);
        var failed = Assert.Single(await OfTypeAsync(NotificationType.RunFailed));

        var acted = await ReadAsync(await ActAsync(failed, "Rerun"));

        Assert.True(acted.GetProperty("resolved").GetBoolean());
        var runs = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs?automationId={id}&pageSize=10"));
        Assert.Equal(2, runs.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Reactivate_from_the_suspension_notification_puts_the_automation_back_to_active()
    {
        await SetSettingsAsync(failuresToSuspend: 1);
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Frágil", steps: [Step("pesquisa", maxRetries: 0)]);
        await FinishAsync(await RunAsync(id));
        Assert.Equal("Suspended", await _kit.AutomationStatusAsync(id));
        var suspended = Assert.Single(await OfTypeAsync(NotificationType.AutomationSuspended));

        await ReadAsync(await ActAsync(suspended, "Reactivate"));

        Assert.Equal("Active", await _kit.AutomationStatusAsync(id));
    }

    [Fact]
    public async Task Run_now_from_the_missed_runs_notification_starts_a_run()
    {
        var triggers = new object[] { new { schedule = new { type = "FixedTimes", times = new[] { "03:00" } } } };
        _kit.Clock.Set(U(16, 0));
        var id = await _kit.CreateAutomationAsync("Madrugada", steps: [Step("pesquisa")], triggers: triggers, settings: new { missedRunPolicy = "Ignore" });
        foreach (var day in new[] { 16, 17, 18 })
        {
            _kit.Clock.Set(U(day, 8));
            await _kit.SendAsync(new EnqueueDueRunsCommand());
        }

        var missed = Assert.Single(await OfTypeAsync(NotificationType.MissedRuns));
        await ReadAsync(await ActAsync(missed, "RunNow"));

        var runs = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs?automationId={id}&pageSize=10"));
        Assert.Equal(1, runs.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Navigation_only_actions_actions_of_another_type_and_unknown_ids_are_refused()
    {
        _kit.Executor.Script("pesquisa", Ok("a", Blocked("a")));
        var id = await _kit.CreateAutomationAsync("Bloqueio", steps: [Step("pesquisa")]);
        await _kit.AdvanceAsync(await RunAsync(id));
        var blocked = Assert.Single(await OfTypeAsync(NotificationType.ActionBlocked));

        Assert.Equal(HttpStatusCode.BadRequest, (await ActAsync(blocked, "GrantPermission")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ActAsync(blocked, "OpenSettings")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ActAsync(blocked, "Approve")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _kit.Client.PostAsJsonAsync($"/api/v1/notifications/{Guid.NewGuid()}/actions/Approve", new { })).StatusCode);
    }

    // ---------- silêncio e alertas (RN-N08 a RN-N11)

    [Fact]
    public async Task High_and_medium_notifications_ask_for_an_alert_and_low_ones_do_not()
    {
        var details = new StepRunDetails(BlockedActions: [new BlockedAction("WebSearch", "x")]);
        _kit.Executor.Script("pesquisa", Ok("a", details));
        var automation = await _kit.CreateAutomationAsync("Aviso", steps: [Step("pesquisa")]);
        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{automation}/notification-preferences",
            new { preferences = new Dictionary<string, bool> { ["RunCompleted"] = true } }));

        await FinishAsync(await RunAsync(automation));

        Assert.True((await OfTypeAsync(NotificationType.ActionBlocked)).Single().GetProperty("alert").GetBoolean());
        Assert.False((await OfTypeAsync(NotificationType.RunCompleted)).Single().GetProperty("alert").GetBoolean());
    }

    [Fact]
    public async Task During_the_quiet_hours_the_notification_is_recorded_without_alert()
    {
        await SetSettingsAsync(quiet: true, osAlerts: true);
        _kit.Clock.Set(U(17, 3));
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Madrugada", steps: [Step("pesquisa", maxRetries: 0)]);

        await FinishAsync(await RunAsync(id));

        var failed = Assert.Single(await OfTypeAsync(NotificationType.RunFailed));
        Assert.False(failed.GetProperty("alert").GetBoolean());
        Assert.Empty(_kit.OsAlerts.Alerts);
    }

    [Fact]
    public async Task Outside_the_quiet_hours_the_same_failure_alerts()
    {
        await SetSettingsAsync(quiet: true, osAlerts: true);
        _kit.Clock.Set(U(17, 9));
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Dia", steps: [Step("pesquisa", maxRetries: 0)]);

        await FinishAsync(await RunAsync(id));

        Assert.True((await OfTypeAsync(NotificationType.RunFailed)).Single().GetProperty("alert").GetBoolean());
    }

    [Fact]
    public async Task A_muted_automation_keeps_recording_without_alert_until_the_silence_ends()
    {
        _kit.Executor.Script("pesquisa", Failure(), Failure());
        var id = await _kit.CreateAutomationAsync("Pesquisa diária", steps: [Step("pesquisa", maxRetries: 0)], settings: new { overlapPolicy = "Queue" });
        var muted = await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{id}/notifications/mute", new { mode = "OneDay" }));
        Assert.True(muted.GetProperty("muted").GetBoolean());

        await FinishAsync(await RunAsync(id));
        Assert.False((await OfTypeAsync(NotificationType.RunFailed)).Single().GetProperty("alert").GetBoolean());

        _kit.Clock.Advance(TimeSpan.FromHours(25));
        await FinishAsync(await RunAsync(id));

        Assert.Equal([true, false], (await OfTypeAsync(NotificationType.RunFailed)).Select(n => n.GetProperty("alert").GetBoolean()));
    }

    [Theory]
    [InlineData("OneHour", 61)]
    [InlineData("OneDay", 60 * 24 + 1)]
    public async Task Timed_mutes_end_on_their_own_and_until_reactivated_does_not(string mode, int minutesLater)
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);
        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{id}/notifications/mute", new { mode }));
        Assert.True((await ReadAsync(await _kit.Client.GetAsync($"/api/v1/automations/{id}/notification-preferences"))).GetProperty("muted").GetBoolean());

        _kit.Clock.Advance(TimeSpan.FromMinutes(minutesLater));
        Assert.False((await ReadAsync(await _kit.Client.GetAsync($"/api/v1/automations/{id}/notification-preferences"))).GetProperty("muted").GetBoolean());

        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{id}/notifications/mute", new { mode = "UntilReactivated" }));
        _kit.Clock.Advance(TimeSpan.FromDays(400));
        Assert.True((await ReadAsync(await _kit.Client.GetAsync($"/api/v1/automations/{id}/notification-preferences"))).GetProperty("muted").GetBoolean());

        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{id}/notifications/mute", new { mode = "Off" }));
        Assert.False((await ReadAsync(await _kit.Client.GetAsync($"/api/v1/automations/{id}/notification-preferences"))).GetProperty("muted").GetBoolean());
    }

    [Fact]
    public async Task An_invalid_mute_mode_is_400()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa")]);

        var response = await _kit.Client.PostAsync($"/api/v1/automations/{id}/notifications/mute",
            new StringContent("""{"mode":99}""", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- 3.3 hub

    private async Task<HubConnection> ConnectAsync(Action<HubConnection> subscribe)
    {
        var hub = HubClient.Build(_kit.Factory, _kit.Token);
        subscribe(hub);
        await hub.StartAsync();
        return hub;
    }

    [Fact]
    public async Task The_hub_announces_new_notifications_with_the_alert_flag_and_reads_with_the_counter()
    {
        var created = new TaskCompletionSource<JsonElement>();
        var read = new TaskCompletionSource<JsonElement>();
        await using var hub = await ConnectAsync(h =>
        {
            h.On<JsonElement>("NotificationCreated", payload => created.TrySetResult(payload));
            h.On<JsonElement>("NotificationsRead", payload => read.TrySetResult(payload));
        });
        _kit.Executor.Script("pesquisa", Failure());
        var id = await _kit.CreateAutomationAsync("Falha", steps: [Step("pesquisa", maxRetries: 0)]);

        await FinishAsync(await RunAsync(id));
        var notification = await created.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal("RunFailed", notification.GetProperty("type").GetString());
        Assert.True(notification.GetProperty("alert").GetBoolean());
        Assert.Equal("High", notification.GetProperty("priority").GetString());

        await _kit.Client.PostAsync("/api/v1/notifications/read-all", null);
        var payload = await read.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(payload.GetProperty("all").GetBoolean());
        Assert.Equal(0, payload.GetProperty("unread").GetInt32());
    }

    [Fact]
    public async Task The_hub_announces_a_grouped_or_resolved_notification_as_an_update()
    {
        var updates = new List<JsonElement>();
        var arrived = new TaskCompletionSource();
        await using var hub = await ConnectAsync(h => h.On<JsonElement>("NotificationUpdated", payload =>
        {
            lock (updates)
                updates.Add(payload);
            arrived.TrySetResult();
        }));
        var id = await ApprovalAutomationAsync();
        var runId = await RunAsync(id);
        await _kit.AdvanceAsync(runId);

        await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/approve", new { });
        await arrived.Task.WaitAsync(TimeSpan.FromSeconds(10));

        lock (updates)
            Assert.Contains(updates, u => u.GetProperty("resolved").GetBoolean());
    }

    // ---------- 4.1 alerta do sistema operacional

    [Fact]
    public async Task With_the_option_on_and_no_screen_connected_a_high_priority_alert_goes_to_the_system()
    {
        await SetSettingsAsync(osAlerts: true);
        var id = await ApprovalAutomationAsync();

        await _kit.AdvanceAsync(await RunAsync(id));

        var alert = Assert.Single(_kit.OsAlerts.Alerts);
        Assert.Equal("Aprovação pendente", alert.Title);
        Assert.Contains("Novas features", alert.Message);
    }

    [Fact]
    public async Task A_connected_screen_means_no_system_alert()
    {
        await SetSettingsAsync(osAlerts: true);
        await using var hub = await ConnectAsync(_ => { });
        var id = await ApprovalAutomationAsync();

        await _kit.AdvanceAsync(await RunAsync(id));

        Assert.Empty(_kit.OsAlerts.Alerts);
        Assert.Single(await OfTypeAsync(NotificationType.ApprovalPending));
    }

    [Fact]
    public async Task With_the_option_off_low_priority_muted_or_grouped_events_never_alert_the_system()
    {
        var details = new StepRunDetails(BlockedActions: [new BlockedAction("WebSearch", "x")]);
        _kit.Executor.Script("pesquisa", Ok("a", details));
        var offId = await _kit.CreateAutomationAsync("Opção desligada", steps: [Step("pesquisa")]);
        await _kit.AdvanceAsync(await RunAsync(offId));
        Assert.Empty(_kit.OsAlerts.Alerts);   // opção desligada (padrão)

        await SetSettingsAsync(osAlerts: true);
        var mutedId = await _kit.CreateAutomationAsync("Silenciada", steps: [Step("pesquisa")]);
        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/automations/{mutedId}/notifications/mute", new { mode = "UntilReactivated" }));
        _kit.Executor.Script("pesquisa", Ok("b", details));
        await _kit.AdvanceAsync(await RunAsync(mutedId));
        Assert.Empty(_kit.OsAlerts.Alerts);   // automação silenciada

        var lowId = await _kit.CreateAutomationAsync("Baixa", steps: [Step("pesquisa")]);
        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{lowId}/notification-preferences",
            new { preferences = new Dictionary<string, bool> { ["RunCompleted"] = true } }));
        _kit.Executor.Script("pesquisa", Ok("c"));
        await FinishAsync(await RunAsync(lowId));
        Assert.Empty(_kit.OsAlerts.Alerts);   // prioridade baixa
    }

    [Fact]
    public async Task A_grouped_event_does_not_alert_the_system_again()
    {
        await SetSettingsAsync(osAlerts: true);
        var details = new StepRunDetails(BlockedActions: [new BlockedAction("WebSearch", "x")]);
        _kit.Executor.Script("pesquisa", Ok("a", details), Ok("b", details));
        var id = await _kit.CreateAutomationAsync("Bloqueada", steps: [Step("pesquisa")], settings: new { overlapPolicy = "Queue" });

        await _kit.AdvanceAsync(await RunAsync(id));
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        await _kit.AdvanceAsync(await RunAsync(id));

        Assert.Single(_kit.OsAlerts.Alerts);
        Assert.Equal(2, (await OfTypeAsync(NotificationType.ActionBlocked)).Single().GetProperty("count").GetInt32());
    }

    // ---------- 1.3 migration

    [Fact]
    public async Task The_notifications_table_and_the_automation_columns_come_from_the_migration()
    {
        var columns = await _kit.WithScopeAsync(async sp =>
        {
            var context = sp.GetRequiredService<ExtendFile.Noctua.Infrastructure.Context.AppDbContext>();
            var tables = await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table'").ToListAsync();
            var automations = await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Automations')").ToListAsync();
            var settings = await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('InstanceSettings')").ToListAsync();
            return (tables, automations, settings);
        });

        Assert.Contains("Notifications", columns.tables);
        Assert.Contains("NotificationsMutedUntilUtc", columns.automations);
        Assert.Contains("NotificationPreferences", columns.automations);
        Assert.Contains("OsAlertsEnabled", columns.settings);
    }
}
