using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Ação ao expirar e prorrogação de aprovações, com o executor de etapas falso e SQLite real (RN-S26 a RN-S28).</summary>
public class ApprovalPolicyFlowTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private static object ApprovalLink(string to, string onExpire, int? maxExtensions = null)
        => new
        {
            to,
            requiresApproval = true,
            approvalPolicy = maxExtensions is { } max ? (object)new { onExpire, maxExtensions = max } : new { onExpire }
        };

    private async Task<Guid> RunNowAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var result = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value.Id;
    }

    private async Task<Guid> AwaitingAsync(string onExpire, int? maxExtensions = null)
    {
        var id = await _kit.CreateAutomationAsync(steps:
        [
            WithLinks(Step("pesquisa"), ApprovalLink("plano", onExpire, maxExtensions)),
            Step("plano")
        ]);
        _kit.Executor.Script("pesquisa", StepOutcome.Succeeded(new StepOutput("pesquisado")));
        var runId = await RunNowAsync(id);
        var parked = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.AwaitingApproval, parked.State);
        return runId;
    }

    private static Dictionary<string, object?> WithLinks(Dictionary<string, object?> step, params object[] links)
    {
        step["links"] = links;
        return step;
    }

    private Task<HttpResponseMessage> ExtendAsync(Guid runId, object body)
        => _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/extend", body);

    // ---------- 2.1 salvar com destino de efeito

    [Fact]
    public async Task Saving_a_follow_policy_towards_a_step_that_writes_is_refused_with_the_field_path()
    {
        var board = await _kit.CreateBoardAsync();
        var plan = Step("plano");
        plan["permissions"] = new { writeFiles = true };
        var document = new
        {
            name = "Aprovação com efeito",
            steps = new object[] { WithLinks(Step("pesquisa"), ApprovalLink("plano", "Continue")), plan },
            triggers = new[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = board }
        };

        var response = await _kit.Client.PostAsJsonAsync("/api/v1/automations", document);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("steps[0].links[0].approvalPolicy.onExpire", await response.Content.ReadAsStringAsync());
    }

    // ---------- 2.2 seguir ao expirar

    [Fact]
    public async Task A_follow_policy_approves_on_its_own_when_the_deadline_passes_and_the_next_step_runs()
    {
        var runId = await AwaitingAsync("Continue");

        _kit.Clock.Advance(TimeSpan.FromHours(24));
        var result = (await _kit.SendAsync(new ExpireApprovalsCommand())).Value;

        Assert.Equal(new ExpireApprovalsResult(0, 0, 1), result);
        var queued = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Queued, queued.State);
        var approval = Assert.Single(queued.Approvals);
        Assert.Equal(ApprovalDecision.AutoApproved, approval.Decision);

        var finished = await _kit.AdvanceAsync(runId);
        for (var guard = 0; guard < 10 && finished.State is RunState.Queued or RunState.Running; guard++)
        {
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
            finished = await _kit.AdvanceAsync(runId);
        }

        Assert.Equal(RunState.Completed, finished.State);
        Assert.Contains(finished.Steps, s => s.StepKey == "plano");
    }

    [Fact]
    public async Task Running_the_job_again_after_following_does_not_duplicate_the_decision()
    {
        var runId = await AwaitingAsync("Continue");
        _kit.Clock.Advance(TimeSpan.FromHours(24));
        await _kit.SendAsync(new ExpireApprovalsCommand());

        var again = (await _kit.SendAsync(new ExpireApprovalsCommand())).Value;

        Assert.Equal(new ExpireApprovalsResult(0, 0, 0), again);
        var run = await _kit.GetRunAsync(runId);
        Assert.Single(run.Approvals);
        Assert.Equal(RunState.Queued, run.State);
    }

    [Fact]
    public async Task The_default_policy_still_expires_the_run()
    {
        var runId = await AwaitingAsync("Expire");

        _kit.Clock.Advance(TimeSpan.FromHours(24));
        var result = (await _kit.SendAsync(new ExpireApprovalsCommand())).Value;

        Assert.Equal(new ExpireApprovalsResult(1, 0, 0), result);
        Assert.Equal(RunState.Expired, await _kit.StateOfAsync(runId));
    }

    // ---------- 2.3 prorrogar

    [Fact]
    public async Task Extending_pushes_the_deadline_and_the_one_hour_warning_is_sent_again_for_the_new_one()
    {
        var runId = await AwaitingAsync("Expire");
        var original = (await _kit.GetRunAsync(runId)).Approvals.Single().ExpiresAtUtc;

        _kit.Clock.Advance(TimeSpan.FromHours(23));
        Assert.Equal(new ExpireApprovalsResult(0, 1, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);

        var response = await ExtendAsync(runId, new { minutes = 24 * 60 });
        var run = await ReadAsync(response);
        Assert.Equal(original.AddHours(24), run.GetProperty("approvals")[0].GetProperty("expiresAtUtc").GetDateTime());
        Assert.Equal(1, run.GetProperty("approvals")[0].GetProperty("extensionCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, run.GetProperty("approvals")[0].GetProperty("warnedAtUtc").ValueKind);

        // Antes do aviso novo e do prazo antigo: nada acontece (a execução não expira mais às 24 h).
        _kit.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(new ExpireApprovalsResult(0, 0, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);
        Assert.Equal(RunState.AwaitingApproval, await _kit.StateOfAsync(runId));

        _kit.Clock.Advance(TimeSpan.FromHours(22.5));   // T+47,5 h: falta 30 min para o novo prazo (T+48 h)
        Assert.Equal(new ExpireApprovalsResult(0, 1, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);
    }

    [Fact]
    public async Task The_extension_limit_of_the_link_is_respected_with_409()
    {
        var runId = await AwaitingAsync("Expire", maxExtensions: 1);

        Assert.Equal(HttpStatusCode.OK, (await ExtendAsync(runId, new { minutes = 60 })).StatusCode);
        var second = await ExtendAsync(runId, new { minutes = 60 });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains("Run.ApprovalExtensionLimitReached", await second.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(43201)]
    public async Task An_extension_outside_one_minute_to_thirty_days_is_a_400(int minutes)
    {
        var runId = await AwaitingAsync("Expire");

        var response = await ExtendAsync(runId, new { minutes });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Extending_a_run_that_is_not_waiting_for_approval_is_a_409_and_an_unknown_run_a_404()
    {
        var runId = await AwaitingAsync("Expire");
        await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/reject", new { mode = "End" });

        Assert.Equal(HttpStatusCode.Conflict, (await ExtendAsync(runId, new { minutes = 60 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ExtendAsync(Guid.NewGuid(), new { minutes = 60 })).StatusCode);
    }

    // ---------- 2.4 resumo de efeitos

    private async Task<Guid> AwaitingAtAsync(Dictionary<string, object?> target)
    {
        var id = await _kit.CreateAutomationAsync(steps: [WithLinks(Step("pesquisa"), ApprovalLink(target["key"]!.ToString()!, "Expire")), target]);
        _kit.Executor.Script("pesquisa", StepOutcome.Succeeded(new StepOutput("pesquisado")));
        var runId = await RunNowAsync(id);
        Assert.Equal(RunState.AwaitingApproval, (await _kit.AdvanceAsync(runId)).State);
        return runId;
    }

    [Fact]
    public async Task The_review_of_a_step_that_writes_lists_permissions_commands_and_the_workspace()
    {
        var workspaceId = await _kit.CreateWorkspaceAsync("Kerdos");
        var implement = Step("implementar", workspaceId: workspaceId);
        implement["permissions"] = new { writeFiles = true, allowedCommands = new[] { "git", "dotnet test" }, pushCode = true };
        var runId = await AwaitingAtAsync(implement);

        var review = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/approval/review"));

        Assert.Equal("implementar", review.GetProperty("nextStepKey").GetString());
        Assert.True(review.GetProperty("externalEffect").GetBoolean());
        var permissions = review.GetProperty("permissions");
        Assert.True(permissions.GetProperty("writeFiles").GetBoolean());
        Assert.True(permissions.GetProperty("pushCode").GetBoolean());
        Assert.Equal(["git", "dotnet test"], permissions.GetProperty("allowedCommands").EnumerateArray().Select(e => e.GetString()!).ToArray());
        var workspace = review.GetProperty("workspace");
        Assert.Equal(workspaceId, workspace.GetProperty("id").GetGuid());
        Assert.StartsWith("Kerdos", workspace.GetProperty("name").GetString());
        Assert.False(string.IsNullOrWhiteSpace(workspace.GetProperty("path").GetString()));
    }

    [Fact]
    public async Task The_review_of_a_research_step_has_no_effect_and_no_workspace()
    {
        var research = Step("busca", type: "WebResearch");
        var runId = await AwaitingAtAsync(research);

        var review = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/approval/review"));

        Assert.False(review.GetProperty("externalEffect").GetBoolean());
        Assert.True(review.GetProperty("permissions").GetProperty("webAccess").GetBoolean());
        Assert.False(review.GetProperty("permissions").GetProperty("writeFiles").GetBoolean());
        Assert.Equal(JsonValueKind.Null, review.GetProperty("workspace").ValueKind);
        Assert.Equal(0, review.GetProperty("extensionCount").GetInt32());
        Assert.Equal(3, review.GetProperty("maxExtensions").GetInt32());
    }

    private static Dictionary<string, object?> HttpStep(string key, string method = "Post", string url = "https://api.exemplo.com/deploy", bool verifyTls = true)
    {
        var step = Step(key, instruction: "", type: "Http");
        step["http"] = new { method, url, headers = Array.Empty<object>(), query = Array.Empty<object>(), verifyTls };
        return step;
    }

    [Fact]
    public async Task The_review_of_an_http_step_shows_the_method_and_host_and_flags_it_as_an_external_effect()
    {
        var runId = await AwaitingAtAsync(HttpStep("deploy"));

        var review = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/approval/review"));

        Assert.True(review.GetProperty("externalEffect").GetBoolean());
        var http = review.GetProperty("http");
        Assert.Equal("POST", http.GetProperty("method").GetString());
        Assert.Equal("api.exemplo.com", http.GetProperty("host").GetString());
        Assert.False(http.GetProperty("tlsVerificationDisabled").GetBoolean());
    }

    [Fact]
    public async Task The_review_warns_when_tls_verification_is_off_and_other_steps_have_no_http_summary()
    {
        var insecure = await ReadAsync(await _kit.Client.GetAsync(
            $"/api/v1/runs/{await AwaitingAtAsync(HttpStep("deploy", "Get", "https://interno.exemplo.com:8443/x?y=1", verifyTls: false))}/approval/review"));
        Assert.True(insecure.GetProperty("http").GetProperty("tlsVerificationDisabled").GetBoolean());
        Assert.Equal("interno.exemplo.com:8443", insecure.GetProperty("http").GetProperty("host").GetString());

        var plain = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{await AwaitingAtAsync(Step("busca", type: "WebResearch"))}/approval/review"));
        Assert.Equal(JsonValueKind.Null, plain.GetProperty("http").ValueKind);
    }

    [Fact]
    public async Task Following_automatically_to_an_http_step_is_refused_on_save_with_a_400()
    {
        var response = await _kit.Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Deploy " + Guid.NewGuid().ToString("N")[..6],
            steps = new object[] { WithLinks(Step("pesquisa"), ApprovalLink("deploy", "Continue")), HttpStep("deploy") },
            triggers = new object[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = await _kit.CreateBoardAsync() }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("efeito externo", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_review_needs_a_pending_approval_and_an_existing_run()
    {
        var runId = await AwaitingAsync("Expire");
        await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/reject", new { mode = "End" });

        Assert.Equal(HttpStatusCode.Conflict, (await _kit.Client.GetAsync($"/api/v1/runs/{runId}/approval/review")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _kit.Client.GetAsync($"/api/v1/runs/{Guid.NewGuid()}/approval/review")).StatusCode);
    }

    [Fact]
    public void The_extend_and_review_routes_are_documented_in_the_swagger_document()
    {
        var document = _kit.Factory.Services.GetRequiredService<Swashbuckle.AspNetCore.Swagger.ISwaggerProvider>().GetSwagger("v1");

        var extend = document.Paths["/api/v1/runs/{id}/approval/extend"].Operations!.Values.Single();
        var review = document.Paths["/api/v1/runs/{id}/approval/review"].Operations!.Values.Single();

        Assert.Contains("Prorroga", extend.Summary!);
        Assert.Contains("Resumo de efeitos", review.Summary!);
        Assert.All(new[] { "200", "400", "404", "409" }, code => Assert.Contains(code, extend.Responses!.Keys));
        Assert.All(new[] { "200", "404", "409" }, code => Assert.Contains(code, review.Responses!.Keys));
    }

    // ---------- painel

    private async Task<JsonElement> PendingOnDashboardAsync()
    {
        var dashboard = await ReadAsync(await _kit.Client.GetAsync("/api/v1/dashboard"));
        return Assert.Single(dashboard.GetProperty("pendingApprovals").EnumerateArray());
    }

    [Fact]
    public async Task The_dashboard_shows_step_names_effect_and_the_approval_policy()
    {
        var runId = await AwaitingAsync("Continue", maxExtensions: 5);
        await ExtendAsync(runId, new { minutes = 60 });

        var pending = await PendingOnDashboardAsync();

        Assert.Equal(runId, pending.GetProperty("runId").GetGuid());
        Assert.Equal(("pesquisa", "PESQUISA"), (pending.GetProperty("sourceStepKey").GetString(), pending.GetProperty("sourceStepName").GetString()));
        Assert.Equal(("plano", "PLANO"), (pending.GetProperty("nextStepKey").GetString(), pending.GetProperty("nextStepName").GetString()));
        Assert.False(pending.GetProperty("externalEffect").GetBoolean());
        Assert.Equal("Continue", pending.GetProperty("onExpire").GetString());
        Assert.Equal((1, 5), (pending.GetProperty("extensionCount").GetInt32(), pending.GetProperty("maxExtensions").GetInt32()));
    }

    [Fact]
    public async Task The_dashboard_flags_a_step_with_external_effect()
    {
        var implement = Step("implementar");
        implement["permissions"] = new { writeFiles = true };
        await AwaitingAtAsync(implement);

        Assert.True((await PendingOnDashboardAsync()).GetProperty("externalEffect").GetBoolean());
    }

    [Fact]
    public async Task The_dashboard_lists_the_approval_that_expires_first_on_top()
    {
        var late = await AwaitingAsync("Expire");
        _kit.Clock.Advance(TimeSpan.FromHours(2));
        var later = await AwaitingAsync("Expire");
        await ExtendAsync(late, new { minutes = 24 * 60 });

        var dashboard = await ReadAsync(await _kit.Client.GetAsync("/api/v1/dashboard"));
        var order = dashboard.GetProperty("pendingApprovals").EnumerateArray().Select(a => a.GetProperty("runId").GetGuid()).ToArray();

        Assert.Equal([later, late], order);
    }
}
