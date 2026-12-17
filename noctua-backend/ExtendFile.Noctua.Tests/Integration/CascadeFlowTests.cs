using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BackgroundJobs;
using ExtendFile.Noctua.BackgroundJobs.Execution;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Condições, ramificações, esperas, aprovações, repetição por item e estado final, com o executor de etapas falso.</summary>
public class CascadeFlowTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private static object FieldIs(string op, string value) => new { kind = "Field", field = "relevancia", @operator = op, value };
    private static object Otherwise => new { kind = "Otherwise" };
    private static object Link(string to, object? condition = null, bool approval = false, object? timing = null)
        => new { to, condition, requiresApproval = approval, timing };

    private static Dictionary<string, object?> WithLinks(Dictionary<string, object?> step, params object[] links)
    {
        step["links"] = links;
        return step;
    }

    private static Dictionary<string, object?> WithFields(Dictionary<string, object?> step, params object[] fields)
    {
        step["returnFields"] = fields;
        return step;
    }

    private static readonly object Relevance = new { name = "relevancia", type = "Number", min = 0, max = 10 };
    private static readonly object Features = new { name = "features", type = "TextList" };

    private static StepOutcome Out(string summary, string fields = "{}") => StepOutcome.Succeeded(new StepOutput(summary, fields));
    private static StepOutcome Failure(FailureKind kind = FailureKind.Configuration) => StepOutcome.Failed(new StepFailure(kind, "quebrou"));

    private async Task<Guid> RunNowAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var result = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value.Id;
    }

    /// <summary>Avança a execução até ela parar (não final, não na fila): espera, aprovação ou estado final.</summary>
    private async Task<RunResponse> AdvanceUntilParkedAsync(Guid runId)
    {
        RunResponse run = null!;
        for (var guard = 0; guard < 40; guard++)
        {
            run = await _kit.AdvanceAsync(runId);
            if (run.State is not (RunState.Queued or RunState.Running))
                return run;

            // As passagens são ordenadas pelo horário de início: com o relógio parado todas empatariam.
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        return run;
    }

    private static string Reason(RunResponse run) => run.Reason ?? "";

    // ---------- condições e ramificações (RN-S14, RN-S15, RN-S06)

    private async Task<Guid> KerdosAsync(bool otherwise = true)
        => await _kit.CreateAutomationAsync(steps:
        [
            WithFields(WithLinks(Step("pesquisa"),
                [Link("plano", FieldIs("GreaterThanOrEqual", "7")), Link("ideia", FieldIs("GreaterThanOrEqual", "4")), .. otherwise ? new[] { Link("arquivar", Otherwise) } : []]),
                Relevance),
            Step("plano"), Step("ideia"), .. otherwise ? new[] { Step("arquivar") } : []
        ]);

    [Theory]
    [InlineData(8, "plano")]
    [InlineData(5, "ideia")]
    [InlineData(2, "arquivar")]
    public async Task The_first_true_exit_in_order_decides_the_path(int relevance, string expectedNext)
    {
        _kit.Executor.Script("pesquisa", Out("achei", $$"""{"relevancia":{{relevance}}}"""));
        var runId = await RunNowAsync(await KerdosAsync());

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["pesquisa", expectedNext], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task With_no_true_exit_and_no_otherwise_the_run_is_completed_without_action_and_that_is_not_a_failure()
    {
        _kit.Executor.Script("pesquisa", Out("nada", """{"relevancia":2}"""));
        var runId = await RunNowAsync(await KerdosAsync(otherwise: false));

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.CompletedWithoutAction, run.State);
        Assert.Equal("nenhuma condição verdadeira após PESQUISA", Reason(run));
        Assert.Equal(["pesquisa"], _kit.Executor.CalledKeys);
        Assert.NotEqual(RunState.Failed, run.State);   // "sem ação" não é falha
    }

    [Fact]
    public async Task Every_evaluation_is_saved_with_the_step_result_in_the_same_commit()
    {
        _kit.Executor.Script("pesquisa", Out("achei", """{"relevancia":5}"""));
        var runId = await RunNowAsync(await KerdosAsync());

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal([(0, false), (1, true)], run.Evaluations.Select(e => (e.LinkIndex, e.Result)));
        Assert.All(run.Evaluations, e => Assert.Equal(run.Steps.First().Id, e.StepRunId));
    }

    [Fact]
    public async Task A_restart_between_steps_does_not_ask_the_claude_again()
    {
        // O CLI falso responde SIM à pergunta; o executor falso cuida das etapas.
        using var kit = await CreatePipelineAsync(new PipelineOptions
        {
            FakeExecutor = true,
            Claude = new FakeClaudeOptions { Fixtures = ["condicao-sim.jsonl"] }
        });
        if (kit.Claude is null) return;
        var question = new { kind = "NaturalLanguage", question = "achou algo novo?" };
        var id = await kit.CreateAutomationAsync(steps: [WithLinks(Step("pesquisa"), Link("plano", question)), Step("plano")]);
        kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)));
        var runId = created.Value.Id;

        var afterFirst = await kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Queued, afterFirst.State);
        Assert.Equal(1, kit.Claude.CallCount);
        var evaluation = Assert.Single(afterFirst.Evaluations);
        Assert.True(evaluation.Result);

        using var restarted = await RestartAsync(kit);
        var finished = await restarted.AdvanceAsync(runId);

        Assert.Equal(RunState.Completed, finished.State);
        Assert.Equal(["plano"], restarted.Executor.CalledKeys);
        Assert.Equal(0, restarted.Claude!.CallCount);   // nenhuma pergunta nova depois do reinício
        Assert.Single(finished.Evaluations);
    }

    // ---------- etapa opcional e falha obrigatória (RN-S10)

    [Fact]
    public async Task An_optional_step_that_fails_lets_the_run_continue_as_a_failure_status_and_ends_completed_with_failures()
    {
        var id = await _kit.CreateAutomationAsync(steps:
        [
            Step("pesquisa", to: "ideia"),
            WithLinks(Step("ideia", optional: true, maxRetries: 0),
                Link("alerta", new { kind = "Status", status = "Failure" }), Link("fim", new { kind = "Status", status = "Success" })),
            Step("alerta"), Step("fim")
        ]);
        _kit.Executor.Script("ideia", Failure());
        var runId = await RunNowAsync(id);

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.CompletedWithFailures, run.State);
        Assert.Equal(["pesquisa", "ideia", "alerta"], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task A_required_step_that_fails_ends_the_run_failed_and_the_next_steps_do_not_run()
    {
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", to: "plano", maxRetries: 0), Step("plano")]);
        _kit.Executor.Script("pesquisa", Failure());
        var runId = await RunNowAsync(id);

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(["pesquisa"], _kit.Executor.CalledKeys);
    }

    // ---------- atraso e horário de início (RN-S07)

    [Fact]
    public async Task A_link_with_a_delay_parks_the_run_until_now_plus_the_delay()
    {
        var id = await _kit.CreateAutomationAsync(steps: [WithLinks(Step("pesquisa"), Link("plano", timing: new { delayMinutes = 45 })), Step("plano")]);
        var runId = await RunNowAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Waiting, run.State);
        Assert.Equal(_kit.Clock.UtcNow.AddMinutes(45), run.ResumeAtUtc);
    }

    [Fact]
    public async Task A_start_time_waits_for_the_next_occurrence_and_a_passed_one_runs_right_away()
    {
        await _kit.SetLimitsAsync();   // fuso da instância = UTC: "03:00" é 03:00Z
        var id = await _kit.CreateAutomationAsync(steps: [WithLinks(Step("pesquisa"), Link("plano", timing: new { startAt = "03:00" })), Step("plano")]);
        _kit.Clock.Set(new DateTime(2026, 12, 16, 1, 20, 0, DateTimeKind.Utc));
        var early = await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)));

        var waiting = await _kit.AdvanceAsync(early.Value.Id);

        Assert.Equal(RunState.Waiting, waiting.State);
        Assert.Equal(new DateTime(2026, 12, 16, 3, 0, 0, DateTimeKind.Utc), waiting.ResumeAtUtc);

        // Outra automação: a primeira ainda está em espera e a política padrão pularia uma segunda execução (RN-G08).
        var other = await _kit.CreateAutomationAsync(steps: [WithLinks(Step("pesquisa"), Link("plano", timing: new { startAt = "03:00" })), Step("plano")]);
        _kit.Clock.Set(new DateTime(2026, 12, 17, 3, 10, 0, DateTimeKind.Utc));
        var late = await _kit.SendAsync(new RunNowCommand(other, new RunAutomationRequest(null)));
        var queued = await _kit.AdvanceAsync(late.Value.Id);

        Assert.Equal(RunState.Queued, queued.State);
    }

    // ---------- aprovação (RN-S08, RN-S22 a RN-S25)

    private async Task<(Guid RunId, RunResponse Run)> AwaitingAsync(object? settings = null)
    {
        var id = await _kit.CreateAutomationAsync(settings: settings, steps:
        [
            WithLinks(Step("pesquisa"), Link("plano", approval: true)),
            WithLinks(Step("plano"), Link("fim")), Step("fim")
        ]);
        _kit.Executor.Script("pesquisa", Out("plano proposto", """{"plano":"original"}"""));
        var runId = await RunNowAsync(id);
        return (runId, await _kit.AdvanceAsync(runId));
    }

    private Task<HttpResponseMessage> ApproveAsync(Guid runId, object? body = null)
        => _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/approve", body ?? new { });

    private Task<HttpResponseMessage> RejectAsync(Guid runId, object body)
        => _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/reject", body);

    [Fact]
    public async Task A_link_that_needs_approval_parks_the_run_with_a_deadline_and_the_next_step_waits()
    {
        var (_, run) = await AwaitingAsync();

        Assert.Equal(RunState.AwaitingApproval, run.State);
        var approval = Assert.Single(run.Approvals);
        Assert.Equal(("pesquisa", "plano", ApprovalDecision.Pending), (approval.SourceStepKey, approval.NextStepKey, approval.Decision));
        Assert.Equal(_kit.Clock.UtcNow.AddHours(24), approval.ExpiresAtUtc);   // o padrão da instância
        Assert.Equal(["pesquisa"], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task The_automation_deadline_overrides_the_instance_default()
    {
        var (_, run) = await AwaitingAsync(settings: new { approvalDeadlineHours = 6 });

        Assert.Equal(_kit.Clock.UtcNow.AddHours(6), run.Approvals.Single().ExpiresAtUtc);
    }

    [Fact]
    public async Task Approving_puts_the_run_back_on_the_queue_and_the_next_step_runs()
    {
        var (runId, _) = await AwaitingAsync();

        var response = await ApproveAsync(runId);
        var approved = await ReadAsync(response);

        Assert.Equal("Queued", approved.GetProperty("state").GetString());
        var run = await AdvanceUntilParkedAsync(runId);
        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["pesquisa", "plano", "fim"], _kit.Executor.CalledKeys);
        Assert.Equal(ApprovalDecision.Approved, run.Approvals.Single().Decision);
    }

    [Fact]
    public async Task Approving_with_an_edit_hands_the_edited_output_to_the_next_steps_and_keeps_both_versions()
    {
        var (runId, _) = await AwaitingAsync();

        await ReadAsync(await ApproveAsync(runId, new { editedOutput = new { summary = "plano editado", fields = new { plano = "novo plano" } } }));
        var run = await AdvanceUntilParkedAsync(runId);

        var seen = _kit.Executor.Calls.First(c => c.Step.Key == "plano").PreviousOutputs["pesquisa"];
        Assert.Equal("plano editado", seen.Summary);
        Assert.Contains("novo plano", seen.FieldsJson);
        Assert.Equal([(1, false, "plano proposto"), (2, true, "plano editado")], run.OutputVersions.Select(v => (v.Version, v.Edited, v.Output.Summary)));
    }

    [Fact]
    public async Task An_edit_without_fields_keeps_the_original_fields()
    {
        var (runId, _) = await AwaitingAsync();

        await ReadAsync(await ApproveAsync(runId, new { editedOutput = new { summary = "só o resumo mudou" } }));
        await AdvanceUntilParkedAsync(runId);

        var seen = _kit.Executor.Calls.First(c => c.Step.Key == "plano").PreviousOutputs["pesquisa"];
        Assert.Equal("só o resumo mudou", seen.Summary);
        Assert.Contains("original", seen.FieldsJson);
    }

    [Theory]
    [InlineData("""{"editedOutput":{"summary":""}}""")]
    [InlineData("""{"editedOutput":{"summary":"ok","fields":[1,2]}}""")]
    public async Task An_invalid_edited_output_is_400_and_the_run_keeps_waiting(string body)
    {
        var (runId, _) = await AwaitingAsync();

        var response = await _kit.Client.PostAsync($"/api/v1/runs/{runId}/approval/approve",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(RunState.AwaitingApproval, await _kit.StateOfAsync(runId));
    }

    [Fact]
    public async Task Rejecting_to_end_finishes_the_run_rejected_with_the_reason()
    {
        var (runId, _) = await AwaitingAsync();

        await ReadAsync(await RejectAsync(runId, new { mode = "End", comment = "fora do escopo" }));

        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Rejected, run.State);
        Assert.Equal("fora do escopo", run.Reason);
        Assert.Equal(["pesquisa"], _kit.Executor.CalledKeys);
    }

    [Fact]
    public async Task Redo_without_a_comment_is_400()
    {
        var (runId, _) = await AwaitingAsync();

        var response = await RejectAsync(runId, new { mode = "Redo" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(RunState.AwaitingApproval, await _kit.StateOfAsync(runId));
    }

    [Fact]
    public async Task Redo_reruns_the_previous_step_with_the_original_output_and_the_comment_and_asks_again()
    {
        var (runId, _) = await AwaitingAsync();
        _kit.Executor.Script("pesquisa", Out("plano melhorado", """{"plano":"v2"}"""));

        var queued = await ReadAsync(await RejectAsync(runId, new { mode = "Redo", comment = "faltou o orçamento" }));
        Assert.Equal("Queued", queued.GetProperty("state").GetString());
        _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.AwaitingApproval, run.State);
        var redo = _kit.Executor.Calls.Last(c => c.Step.Key == "pesquisa").Redo!;
        Assert.Equal("faltou o orçamento", redo.ReviewerComment);
        Assert.Equal("plano proposto", redo.PreviousOutput!.Summary);
        Assert.Equal(["pesquisa", "pesquisa"], _kit.Executor.CalledKeys);
        Assert.Equal([ApprovalDecision.RejectedRedo, ApprovalDecision.Pending], run.Approvals.Select(a => a.Decision));
        Assert.Equal([1, 1], run.Steps.Select(s => s.Attempt));   // a refação recomeça a contagem de tentativas
    }

    [Fact]
    public async Task Redo_is_limited_to_three_times_then_409_and_the_user_can_still_approve_or_end()
    {
        var (runId, _) = await AwaitingAsync();
        _kit.Executor.Script("pesquisa", Out("v2"), Out("v3"), Out("v4"));

        for (var i = 0; i < 3; i++)
        {
            await ReadAsync(await RejectAsync(runId, new { mode = "Redo", comment = $"rodada {i}" }));
            await _kit.AdvanceAsync(runId);
        }

        var fourth = await RejectAsync(runId, new { mode = "Redo", comment = "mais uma" });

        Assert.Equal(HttpStatusCode.Conflict, fourth.StatusCode);
        Assert.Equal(RunState.AwaitingApproval, await _kit.StateOfAsync(runId));
        Assert.Equal(HttpStatusCode.OK, (await ApproveAsync(runId)).StatusCode);
    }

    [Fact]
    public async Task Approving_or_rejecting_a_run_that_is_not_waiting_is_409_and_an_unknown_run_is_404()
    {
        var runId = await RunNowAsync(await _kit.CreateAutomationAsync());

        Assert.Equal(HttpStatusCode.Conflict, (await ApproveAsync(runId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await RejectAsync(runId, new { mode = "End" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ApproveAsync(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public void The_approval_routes_are_documented_in_the_swagger_document()
    {
        var document = _kit.Factory.Services.GetRequiredService<Swashbuckle.AspNetCore.Swagger.ISwaggerProvider>().GetSwagger("v1");

        var approve = document.Paths["/api/v1/runs/{id}/approval/approve"].Operations!.Values.Single();
        var reject = document.Paths["/api/v1/runs/{id}/approval/reject"].Operations!.Values.Single();

        Assert.Contains("Aprova", approve.Summary!);
        Assert.Contains("Rejeita", reject.Summary!);
        foreach (var operation in new[] { approve, reject })
            Assert.All(new[] { "200", "400", "404", "409" }, code => Assert.Contains(code, operation.Responses!.Keys));
    }

    // ---------- expiração (RN-S09)

    [Fact]
    public async Task The_warning_comes_one_hour_before_and_only_once_then_the_run_expires_at_the_deadline()
    {
        var (runId, _) = await AwaitingAsync();

        _kit.Clock.Advance(TimeSpan.FromHours(22));
        Assert.Equal(new ExpireApprovalsResult(0, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);

        _kit.Clock.Advance(TimeSpan.FromHours(1));   // falta 1 h
        Assert.Equal(new ExpireApprovalsResult(0, 1), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);
        Assert.Equal(new ExpireApprovalsResult(0, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);
        Assert.NotNull((await _kit.GetRunAsync(runId)).Approvals.Single().WarnedAtUtc);
        Assert.Equal(RunState.AwaitingApproval, await _kit.StateOfAsync(runId));

        _kit.Clock.Advance(TimeSpan.FromHours(1));   // prazo
        Assert.Equal(new ExpireApprovalsResult(1, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);

        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Expired, run.State);
        Assert.Equal(ApprovalDecision.Expired, run.Approvals.Single().Decision);
        Assert.Equal(new ExpireApprovalsResult(0, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);
    }

    [Fact]
    public async Task An_approval_answered_before_the_deadline_never_expires()
    {
        var (runId, _) = await AwaitingAsync();
        await ReadAsync(await ApproveAsync(runId));

        _kit.Clock.Advance(TimeSpan.FromDays(3));

        Assert.Equal(new ExpireApprovalsResult(0, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));
    }

    [Fact]
    public async Task The_expiration_job_expires_due_approvals_on_its_own()
    {
        var (runId, _) = await AwaitingAsync();
        _kit.Clock.Advance(TimeSpan.FromHours(25));
        var job = new ApprovalExpirationJob(
            _kit.Factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new BackgroundJobsSettings { ApprovalExpirationIntervalSeconds = 1 },
            _kit.Factory.Services.GetRequiredService<ILoggerManager>());

        await job.StartAsync(CancellationToken.None);
        var expired = await ClaudeTestKit.WaitUntilAsync(() => _kit.StateOfAsync(runId).GetAwaiter().GetResult() == RunState.Expired, TimeSpan.FromSeconds(15));
        await job.StopAsync(CancellationToken.None);

        Assert.True(expired);
    }

    // ---------- repetição por item (RN-S17 a RN-S21)

    private static string FeatureList(int count) => JsonSerializer.Serialize(new { features = Enumerable.Range(1, count).Select(i => $"feature {i}") });

    private async Task<Guid> RepeatAutomationAsync(int? max = null, bool twoStepBlock = false)
    {
        var repeat = new { sourceStepKey = "pesquisa", field = "features", maxItems = max, endStepKey = twoStepBlock ? "abrir_pr" : null };
        var implement = Step("implementar", "Implemente {item}");
        implement["repeat"] = repeat;

        var steps = new List<object>
        {
            WithFields(Step("pesquisa", to: "implementar"), Features),
            twoStepBlock ? WithLinks(implement, Link("abrir_pr")) : WithLinks(implement, Link("resumo")),
        };
        if (twoStepBlock)
            steps.Add(WithLinks(Step("abrir_pr"), Link("resumo")));
        steps.Add(Step("resumo", "Resuma: {etapas.implementar.itens}"));

        return await _kit.CreateAutomationAsync(steps: [.. steps]);
    }

    [Fact]
    public async Task Seven_features_with_a_maximum_of_five_run_one_at_a_time_and_two_are_not_processed()
    {
        _kit.Executor.Script("pesquisa", Out("7 features", FeatureList(7)));
        var runId = await RunNowAsync(await RepeatAutomationAsync(max: 5));

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        var implementations = _kit.Executor.Calls.Where(c => c.Step.Key == "implementar").ToList();
        Assert.Equal(["feature 1", "feature 2", "feature 3", "feature 4", "feature 5"], implementations.Select(c => c.Item));
        Assert.Equal([0, 1, 2, 3, 4], implementations.Select(c => c.ItemIndex));
        Assert.Equal(7, run.Items.Count);
        Assert.Equal(5, run.Items.Count(i => i.State == ItemRunState.Succeeded));
        Assert.Equal(2, run.Items.Count(i => i.State == ItemRunState.NotProcessed));
        Assert.Equal(["pesquisa", .. Enumerable.Repeat("implementar", 5), "resumo"], _kit.Executor.CalledKeys);

        // A etapa depois do bloco recebe a lista com os resultados, inclusive os não processados.
        var itens = JsonDocument.Parse(_kit.Executor.Calls.Last().PreviousOutputs["implementar"].FieldsJson).RootElement.GetProperty("itens");
        Assert.Equal(7, itens.GetArrayLength());
        Assert.Equal("nao_processado", itens[6].GetProperty("estado").GetString());
        Assert.Equal("sucesso", itens[0].GetProperty("estado").GetString());
    }

    [Fact]
    public async Task Every_step_of_the_block_runs_for_an_item_before_the_next_item_starts()
    {
        _kit.Executor.Script("pesquisa", Out("3 features", FeatureList(3)));
        var runId = await RunNowAsync(await RepeatAutomationAsync(twoStepBlock: true));

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(
            ["pesquisa", "implementar", "abrir_pr", "implementar", "abrir_pr", "implementar", "abrir_pr", "resumo"],
            _kit.Executor.CalledKeys);
        Assert.Equal([null, "feature 1", "feature 1", "feature 2", "feature 2", "feature 3", "feature 3", null], _kit.Executor.Calls.Select(c => c.Item));
        Assert.Equal(3, run.Items.Count(i => i.State == ItemRunState.Succeeded));
    }

    [Fact]
    public async Task A_failing_item_does_not_stop_the_others_and_the_run_ends_completed_with_failures()
    {
        _kit.Executor.Script("pesquisa", Out("3 features", FeatureList(3)));
        _kit.Executor.Script("implementar", Out("ok 1"), Failure(), Out("ok 3"));
        var runId = await RunNowAsync(await RepeatAutomationAsync());

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.CompletedWithFailures, run.State);
        Assert.Equal([ItemRunState.Succeeded, ItemRunState.Failed, ItemRunState.Succeeded], run.Items.Select(i => i.State));
        Assert.Equal("quebrou", run.Items[1].FailureMessage);
        Assert.Equal(3, _kit.Executor.CalledKeys.Count(k => k == "implementar"));
        Assert.Contains("resumo", _kit.Executor.CalledKeys);   // a etapa depois do bloco ainda roda
    }

    [Fact]
    public async Task When_every_item_fails_the_run_fails()
    {
        _kit.Executor.Script("pesquisa", Out("3 features", FeatureList(3)));
        _kit.Executor.Script("implementar", Failure(), Failure(), Failure());
        var runId = await RunNowAsync(await RepeatAutomationAsync());

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal("todos os itens falharam", run.Reason);
        Assert.All(run.Items, i => Assert.Equal(ItemRunState.Failed, i.State));
    }

    [Fact]
    public async Task An_empty_list_skips_the_block_and_the_flow_goes_on()
    {
        _kit.Executor.Script("pesquisa", Out("nada", FeatureList(0)));
        var runId = await RunNowAsync(await RepeatAutomationAsync());

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["pesquisa", "resumo"], _kit.Executor.CalledKeys);
        Assert.Empty(run.Items);
    }

    [Fact]
    public async Task The_default_maximum_of_the_instance_applies_when_the_step_sets_none()
    {
        _kit.Executor.Script("pesquisa", Out("8 features", FeatureList(8)));
        var runId = await RunNowAsync(await RepeatAutomationAsync());

        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(5, run.Items.Count(i => i.State == ItemRunState.Succeeded));   // RN-S18: padrão 5
        Assert.Equal(3, run.Items.Count(i => i.State == ItemRunState.NotProcessed));
    }

    [Fact]
    public async Task A_retry_inside_an_item_does_not_spend_the_attempts_of_the_other_items()
    {
        _kit.Executor.Script("pesquisa", Out("2 features", FeatureList(2)));
        _kit.Executor.Script("implementar", StepOutcome.Failed(new StepFailure(FailureKind.Temporary, "rede")), Out("ok 1"), Out("ok 2"));
        var runId = await RunNowAsync(await RepeatAutomationAsync());

        await _kit.AdvanceAsync(runId);                                   // pesquisa
        var first = await _kit.AdvanceAsync(runId);                       // item 1, tentativa 1 falha
        Assert.Equal(RunState.Waiting, first.State);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns.WakeWaitingRunsCommand());
        var run = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        var attempts = run.Steps.Where(s => s.StepKey == "implementar").Select(s => (s.ItemIndex, s.Attempt)).ToList();
        Assert.Equal([(0, 1), (0, 2), (1, 1)], attempts);
    }
}
