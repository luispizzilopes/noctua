using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumeRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetResumeOptions;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Retomar uma execução a partir de qualquer etapa do caminho percorrido, com o executor de etapas falso (RN-E12 a RN-E14).</summary>
public class ResumeRunTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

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

    private static StepOutcome Out(string summary, string fields = "{}", StepRunDetails? details = null)
        => StepOutcome.Succeeded(new StepOutput(summary, fields), details);

    private static StepRunDetails WithUsage(StepArtifacts? artifacts = null)
        => new(EffectiveModel: "opus", Usage: new StepUsage(1000, 500, 100, 0, 0, null), Artifacts: artifacts);

    private async Task<Guid> RunNowAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var result = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value.Id;
    }

    /// <summary>Avança até a execução sair da fila (termina, espera ou pede aprovação).</summary>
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

    private async Task<Guid> ThreeStepAutomationAsync()
        => await _kit.CreateAutomationAsync(
            steps: [Step("pesquisa", to: "plano"), Step("plano", to: "pr"), Step("pr")],
            variables: [new { name = "tema", defaultValue = "saude" }]);

    private async Task<RunResponse> ResumeAsync(Guid runId, string from, string? instruction = null, Dictionary<string, string>? variables = null)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var result = await _kit.SendAsync(new ResumeRunCommand(runId, new ResumeRequest(from, instruction, variables)));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value;
    }

    // ---------- 2.2, 2.3, 2.4 retomar do meio

    [Fact]
    public async Task Resuming_from_the_middle_skips_the_earlier_steps_adjusts_only_the_new_run_and_costs_nothing_for_them()
    {
        var automation = await ThreeStepAutomationAsync();
        _kit.Executor.Script("pesquisa", Out("achei 3 coisas", details: WithUsage()));
        var original = await RunNowAsync(automation);
        Assert.Equal(RunState.Completed, (await AdvanceUntilParkedAsync(original)).State);
        Assert.Equal(["pesquisa", "plano", "pr"], _kit.Executor.CalledKeys);

        var resumed = await ResumeAsync(original, "plano", "foque em acessibilidade", new() { ["tema"] = "financas" });

        Assert.Equal((original, TriggerKind.Rerun, "plano", RunState.Queued), (resumed.RerunOfId, resumed.Trigger, resumed.NextStepKey, resumed.State));
        Assert.Equal(new ResumeOriginResponse(original, "plano", "foque em acessibilidade", new Dictionary<string, string> { ["tema"] = "financas" }),
            resumed.ResumeOrigin, new ResumeOriginComparer());
        var reused = Assert.Single(resumed.Steps);
        Assert.Equal((StepRunState.Reused, original), (reused.State, reused.ReusedFromRunId));

        var finished = await AdvanceUntilParkedAsync(resumed.Id);

        Assert.Equal(RunState.Completed, finished.State);
        // A pesquisa não rodou de novo; só plano e pr.
        Assert.Equal(["pesquisa", "plano", "pr", "plano", "pr"], _kit.Executor.CalledKeys);
        var plan = _kit.Executor.Calls[3];
        Assert.Equal("foque em acessibilidade", plan.Step.Instruction);
        Assert.Equal("financas", plan.Variables["tema"]);
        Assert.Equal("achei 3 coisas", plan.PreviousOutputs["pesquisa"].Summary);
        // O ajuste vale só na etapa escolhida.
        Assert.Equal("Faça pr.", _kit.Executor.Calls[4].Step.Instruction);

        // Etapa reaproveitada não consome: nenhum uso foi registrado nela, e a original continua com o dela.
        Assert.All(finished.Steps.Where(s => s.State == StepRunState.Reused), s => Assert.Null(s.Details?.Usage));
        Assert.Equal(500, (await _kit.GetRunAsync(original)).Steps.Single(s => s.StepKey == "pesquisa").Details!.Usage!.InputTokens);
    }

    [Fact]
    public async Task The_automation_and_the_original_run_do_not_change_when_a_run_is_resumed_with_adjustments()
    {
        var automation = await ThreeStepAutomationAsync();
        var original = await RunNowAsync(automation);
        await AdvanceUntilParkedAsync(original);
        var before = await _kit.GetAutomationAsync(automation);

        await ResumeAsync(original, "plano", "outra instrução", new() { ["tema"] = "financas" });

        var after = await _kit.GetAutomationAsync(automation);
        Assert.Equal(before.GetRawText(), after.GetRawText());
        Assert.Equal(1, after.GetProperty("currentVersion").GetInt32());
        Assert.Equal("Faça plano.", after.GetProperty("definition").GetProperty("steps")[1].GetProperty("instruction").GetString());
        var kept = await _kit.GetRunAsync(original);
        Assert.Null(kept.ResumeOrigin);
        Assert.Equal("saude", kept.Variables.GetValueOrDefault("tema", "saude"));
    }

    [Fact]
    public async Task A_resume_uses_the_version_of_the_original_even_if_the_automation_changed()
    {
        var automation = await ThreeStepAutomationAsync();
        var original = await RunNowAsync(automation);
        await AdvanceUntilParkedAsync(original);
        var newer = await _kit.GetAutomationAsync(automation);
        var edit = JsonSerializer.Deserialize<Dictionary<string, object?>>(newer.GetProperty("definition").GetRawText())!;
        edit["steps"] = new object[] { Step("pesquisa", to: "plano"), Step("plano", "Instrução NOVA.", to: "pr"), Step("pr") };
        var edited = await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{automation}", edit));
        Assert.Equal(2, edited.GetProperty("currentVersion").GetInt32());

        var resumed = await ResumeAsync(original, "plano");
        await AdvanceUntilParkedAsync(resumed.Id);

        Assert.Equal(1, resumed.AutomationVersion);
        Assert.Equal("Faça plano.", _kit.Executor.Calls[3].Step.Instruction);
    }

    [Fact]
    public async Task Resuming_from_the_failed_step_goes_through_the_same_path()
    {
        var automation = await ThreeStepAutomationAsync();
        _kit.Executor.Script("plano", StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou")));
        var original = await RunNowAsync(automation);
        Assert.Equal(RunState.Failed, (await AdvanceUntilParkedAsync(original)).State);

        var rerun = (await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.RerunRun.RerunRunCommand(
            original, new RerunRequest(FromFailedStep: true)))).Value;

        Assert.Equal("plano", rerun.ResumeOrigin!.FromStepKey);
        Assert.Equal(original, rerun.ResumeOrigin.RunId);
        Assert.Equal(["pesquisa"], rerun.Steps.Select(s => s.StepKey));
    }

    // ---------- repetição por item

    private async Task<Guid> RepeatAutomationAsync()
    {
        var implement = WithLinks(Step("implementar", "Implemente {item}"), new { to = "abrir_pr" });
        implement["repeat"] = new { sourceStepKey = "pesquisa", field = "features", endStepKey = "abrir_pr" };
        return await _kit.CreateAutomationAsync(steps:
        [
            WithFields(Step("pesquisa", to: "implementar"), new { name = "features", type = "TextList" }),
            implement,
            WithLinks(Step("abrir_pr"), new { to = "resumo" }),
            Step("resumo", "Resuma: {etapas.implementar.itens}")
        ]);
    }

    [Fact]
    public async Task A_step_inside_a_repeat_block_resumes_at_the_start_of_the_block_with_every_item()
    {
        var automation = await RepeatAutomationAsync();
        _kit.Executor.Script("pesquisa", Out("2 features", JsonSerializer.Serialize(new { features = new[] { "a", "b" } })));
        var original = await RunNowAsync(automation);
        Assert.Equal(RunState.Completed, (await AdvanceUntilParkedAsync(original)).State);

        var resumed = await ResumeAsync(original, "abrir_pr");
        var finished = await AdvanceUntilParkedAsync(resumed.Id);

        Assert.Equal("implementar", resumed.NextStepKey);
        Assert.Equal(RunState.Completed, finished.State);
        Assert.Equal(
            ["pesquisa", "implementar", "abrir_pr", "implementar", "abrir_pr", "resumo",
             "implementar", "abrir_pr", "implementar", "abrir_pr", "resumo"],
            _kit.Executor.CalledKeys);
        Assert.Equal(["a", "b"], finished.Items.OrderBy(i => i.Index).Select(i => i.Value));
        Assert.All(finished.Items, i => Assert.Equal(ItemRunState.Succeeded, i.State));
    }

    [Fact]
    public async Task A_step_after_the_block_keeps_the_item_list_of_the_original()
    {
        var automation = await RepeatAutomationAsync();
        _kit.Executor.Script("pesquisa", Out("2 features", JsonSerializer.Serialize(new { features = new[] { "a", "b" } })));
        var original = await RunNowAsync(automation);
        await AdvanceUntilParkedAsync(original);

        var resumed = await ResumeAsync(original, "resumo");
        await AdvanceUntilParkedAsync(resumed.Id);

        Assert.Equal(["pesquisa", "implementar", "abrir_pr", "implementar", "abrir_pr", "resumo", "resumo"], _kit.Executor.CalledKeys);
        var itens = JsonDocument.Parse(_kit.Executor.Calls.Last().PreviousOutputs["implementar"].FieldsJson).RootElement.GetProperty("itens");
        Assert.Equal(2, itens.GetArrayLength());
    }

    // ---------- 2.1 opções

    [Fact]
    public async Task Options_list_the_path_with_what_each_choice_reuses_and_the_external_effects_already_done()
    {
        var automation = await ThreeStepAutomationAsync();
        _kit.Executor.Script("pesquisa", Out("achei", details: WithUsage()));
        _kit.Executor.Script("plano", Out("plano", details: WithUsage(new StepArtifacts(["PLANO.md"], [], "noctua/kerdos/2026-12-22-0900", "https://github.com/acme/kerdos/pull/42"))));
        var original = await RunNowAsync(automation);
        await AdvanceUntilParkedAsync(original);

        var options = (await _kit.SendAsync(new GetResumeOptionsQuery(original))).Value;

        Assert.Equal(["pesquisa", "plano", "pr"], options.Steps.Select(s => s.StepKey));
        var first = options.Steps[0];
        Assert.Empty(first.ReusedStepKeys);
        Assert.Null(first.ReusedOutputsAtUtc);
        Assert.Empty(first.Effects);
        var last = options.Steps[2];
        Assert.Equal(["pesquisa", "plano"], last.ReusedStepKeys);
        Assert.NotNull(last.ReusedOutputsAtUtc);
        Assert.Equal(StepRunState.Succeeded, last.State);
        Assert.Contains(last.Effects, e => e is { Kind: "pull-request", Value: "https://github.com/acme/kerdos/pull/42", StepKey: "plano", StepName: "PLANO" });
        Assert.Contains(last.Effects, e => e is { Kind: "branch", Value: "noctua/kerdos/2026-12-22-0900" });
        Assert.Contains(last.Effects, e => e is { Kind: "file", Value: "PLANO.md" });
        // Retomar do plano reaproveita só a pesquisa, que não fez nada fora do Noctua.
        Assert.Empty(options.Steps[1].Effects);
    }

    [Fact]
    public async Task Options_only_include_the_steps_the_run_reached()
    {
        var automation = await _kit.CreateAutomationAsync(
            steps: [Step("pesquisa", to: "plano"), Step("plano", to: "pr"), Step("pr")]);
        _kit.Executor.Script("plano", StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou")));
        var original = await RunNowAsync(automation);
        await AdvanceUntilParkedAsync(original);

        var options = (await _kit.SendAsync(new GetResumeOptionsQuery(original))).Value;

        Assert.Equal(["pesquisa", "plano"], options.Steps.Select(s => s.StepKey));
        Assert.Equal(StepRunState.Failed, options.Steps[1].State);
    }

    // ---------- 3.2 rotas e recusas

    [Fact]
    public async Task The_routes_return_options_and_create_the_resumed_run()
    {
        var automation = await ThreeStepAutomationAsync();
        var original = await RunNowAsync(automation);
        await AdvanceUntilParkedAsync(original);

        var options = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{original}/resume-options"));
        var resumed = await ReadAsync(await _kit.Client.PostAsJsonAsync(
            $"/api/v1/runs/{original}/resume", new { fromStepKey = "plano", instructionOverride = "mais curto", variableOverrides = new { tema = "financas" } }));

        Assert.Equal(["pesquisa", "plano", "pr"], options.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("stepKey").GetString()));
        Assert.Equal("Rerun", resumed.GetProperty("trigger").GetString());
        Assert.Equal(original, resumed.GetProperty("rerunOfId").GetGuid());
        Assert.Equal("mais curto", resumed.GetProperty("resumeOrigin").GetProperty("instructionOverride").GetString());
        Assert.Equal("Reused", resumed.GetProperty("steps")[0].GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_run_still_active_is_refused_with_conflict()
    {
        var automation = await ThreeStepAutomationAsync();
        var queued = await RunNowAsync(automation);

        await (await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{queued}/resume", new { fromStepKey = "pesquisa" }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Run.NotFinal");
        await (await _kit.Client.GetAsync($"/api/v1/runs/{queued}/resume-options")).AssertProblemAsync(HttpStatusCode.Conflict, "Run.NotFinal");
    }

    /// <summary>400 com o campo no mapa de erros da resposta.</summary>
    private static async Task AssertInvalidFieldAsync(HttpResponseMessage response, string field)
    {
        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "Validation");
        using var json = await response.ReadJsonAsync();
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(field, out _), $"sem o campo {field}: {json.RootElement}");
    }

    [Fact]
    public async Task A_step_outside_the_path_or_a_wrong_request_is_refused_with_bad_request()
    {
        var automation = await ThreeStepAutomationAsync();
        _kit.Executor.Script("plano", StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou")));
        var original = await RunNowAsync(automation);
        await AdvanceUntilParkedAsync(original);
        var url = $"/api/v1/runs/{original}/resume";

        await AssertInvalidFieldAsync(await _kit.Client.PostAsJsonAsync(url, new { fromStepKey = "pr" }), "fromStepKey");
        await AssertInvalidFieldAsync(await _kit.Client.PostAsJsonAsync(url, new { fromStepKey = "naoexiste" }), "fromStepKey");
        await AssertInvalidFieldAsync(await _kit.Client.PostAsJsonAsync(url, new { fromStepKey = "" }), "request.fromStepKey");
        await AssertInvalidFieldAsync(
            await _kit.Client.PostAsJsonAsync(url, new { fromStepKey = "plano", variableOverrides = new { naodefinida = "x" } }), "variables.naodefinida");
        await (await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{Guid.NewGuid()}/resume", new { fromStepKey = "plano" }))
            .AssertProblemAsync(HttpStatusCode.NotFound, "Run.NotFound");
    }

    [Fact]
    public async Task Resume_routes_require_the_access_token()
    {
        using var anonymous = _kit.Factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/runs/{Guid.NewGuid()}/resume-options")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync($"/api/v1/runs/{Guid.NewGuid()}/resume", new { fromStepKey = "a" })).StatusCode);
    }

    /// <summary>Compara a origem pelo conteúdo, inclusive os ajustes (o dicionário sozinho compararia por referência).</summary>
    private sealed class ResumeOriginComparer : IEqualityComparer<ResumeOriginResponse?>
    {
        public bool Equals(ResumeOriginResponse? x, ResumeOriginResponse? y)
            => x is not null && y is not null && x.RunId == y.RunId && x.FromStepKey == y.FromStepKey
               && x.InstructionOverride == y.InstructionOverride
               && x.VariableOverrides.OrderBy(v => v.Key).SequenceEqual(y.VariableOverrides.OrderBy(v => v.Key));

        public int GetHashCode(ResumeOriginResponse? obj) => obj?.RunId.GetHashCode() ?? 0;
    }
}
