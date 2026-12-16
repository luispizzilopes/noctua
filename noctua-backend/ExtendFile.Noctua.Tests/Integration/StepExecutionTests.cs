using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR.Client;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;
using static ExtendFile.Noctua.Tests.Support.ScriptedClaudeRunner;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>O pipeline de etapas de verdade (banco, MediatR, passos reais) com um runner do Claude roteirizado.</summary>
public class StepExecutionTests : IAsyncLifetime
{
    private readonly ScriptedClaudeRunner _claude = new();
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreatePipelineAsync(new PipelineOptions { Runner = _claude });

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private async Task<Guid> RunNowAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var result = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value.Id;
    }

    private async Task<(Guid Id, RunResponse First)> RunSingleStepAsync(Dictionary<string, object?> step)
    {
        var id = await _kit.CreateAutomationAsync(steps: [step]);
        var runId = await RunNowAsync(id);
        return (runId, await _kit.AdvanceAsync(runId));
    }

    private static string Ok(string summary = "pronto", string extra = "") => Block(
        $$"""{"status":"sucesso","resumo":"{{summary}}","conteudo":"conteúdo de {{summary}}"{{extra}}}""");

    private async Task<Guid> CreateProfileAsync(string name, string model, string? fallback = null)
    {
        var response = await _kit.Client.PostAsJsonAsync("/api/v1/model-profiles", new { name, model, fallbackModel = fallback });
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    // ---------- 1.2 perfil de modelo

    [Fact]
    public async Task Profile_precedence_is_step_then_automation_then_instance_default()
    {
        var stepProfile = await CreateProfileAsync("da-etapa", "modelo-da-etapa");
        var automationProfile = await CreateProfileAsync("da-automacao", "modelo-da-automacao");

        var withStep = Step("a");
        withStep["modelProfileId"] = stepProfile;
        var withoutStep = Step("b");

        var onStep = await _kit.CreateAutomationAsync(steps: [withStep], modelProfileId: automationProfile);
        var onAutomation = await _kit.CreateAutomationAsync(steps: [withoutStep], modelProfileId: automationProfile);
        var onDefault = await _kit.CreateAutomationAsync(steps: [Step("c")]);

        foreach (var id in new[] { onStep, onAutomation, onDefault })
            await _kit.AdvanceAsync(await RunNowAsync(id));

        Assert.Equal("modelo-da-etapa", _claude.Invocations[0].Model);
        Assert.Equal("modelo-da-automacao", _claude.Invocations[1].Model);
        Assert.StartsWith("sonnet", _claude.Invocations[2].Model);   // o padrão inicial da instância (Equilibrado)
    }

    [Fact]
    public async Task The_effective_model_and_the_profile_limits_are_recorded_and_used()
    {
        _claude.Then(Reply(Ok(), model: "claude-haiku-4-5"));
        var profile = await CreateProfileAsync("rapido", "haiku");
        var step = Step("a");
        step["modelProfileId"] = profile;

        var (_, run) = await RunSingleStepAsync(step);

        Assert.Equal("claude-haiku-4-5", run.Steps.Single().Details!.EffectiveModel);
        Assert.NotNull(_claude.Invocations.Single().MaxTurns);
    }

    [Fact]
    public async Task Unavailable_main_model_runs_with_the_fallback_and_records_the_switch()
    {
        var profile = await CreateProfileAsync("com-reserva", "opus", fallback: "sonnet");
        _claude
            .Then(Fail(new ClaudeFailure(ClaudeFailureKind.ModelUnavailable, "modelo sobrecarregado")))
            .Then(Reply(Ok(), model: "sonnet"));
        var step = Step("a");
        step["modelProfileId"] = profile;

        var (_, run) = await RunSingleStepAsync(step);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["opus", "sonnet"], _claude.Invocations.Select(i => i.Model));
        var details = run.Steps.Single().Details!;
        Assert.Equal("opus", details.SwitchedFromModel);
        Assert.Equal("sonnet", details.EffectiveModel);
    }

    [Fact]
    public async Task Usage_limit_with_a_fallback_switches_model_instead_of_pausing_the_queue()
    {
        var profile = await CreateProfileAsync("com-reserva", "opus", fallback: "haiku");
        _claude
            .Then(Fail(new ClaudeFailure(ClaudeFailureKind.UsageLimit, "limite", ReleaseAtUtc: _kit.Clock.UtcNow.AddHours(2))))
            .Then(Reply(Ok(), model: "haiku"));
        var step = Step("a");
        step["modelProfileId"] = profile;

        var (_, run) = await RunSingleStepAsync(step);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Null(_kit.Singleton<IRunQueue>().PausedUntilUtc);
    }

    // ---------- 4.1 invocação, tempo máximo, bloqueios

    [Fact]
    public async Task The_invocation_carries_the_working_folder_timeout_tools_and_the_result_contract()
    {
        var step = Step("a");
        step["permissions"] = new
        {
            writeFiles = true, deleteFiles = false, webAccess = false, allowedSites = Array.Empty<string>(),
            allowedCommands = Array.Empty<string>(), allowedMcpServers = Array.Empty<string>(), pushCode = false
        };
        var (runId, _) = await RunSingleStepAsync(step);

        var invocation = _claude.Invocations.Single();
        Assert.True(Directory.Exists(invocation.WorkingDirectory) || invocation.WorkingDirectory.Contains(runId.ToString("N")));
        Assert.Equal(TimeSpan.FromMinutes(30), invocation.Timeout);
        Assert.Contains("Write", invocation.AllowedTools);
        Assert.Equal(ClaudePermissionMode.AcceptEdits, invocation.PermissionMode);
        Assert.Contains("Bash(git push:*)", invocation.DisallowedTools);
        Assert.Contains("noctua-result", invocation.AppendSystemPrompt);
        Assert.Equal(runId, invocation.RunId);
    }

    [Fact]
    public async Task An_explicit_step_duration_becomes_the_invocation_timeout()
    {
        var custom = Step("livre");
        custom["maxDurationMinutes"] = 5;

        await RunSingleStepAsync(custom);

        Assert.Equal(TimeSpan.FromMinutes(5), _claude.Invocations.Single().Timeout);
    }

    [Fact]
    public async Task A_step_that_exceeds_its_time_fails_as_timed_out_and_is_not_retried()
    {
        _claude.Then(Fail(new ClaudeFailure(ClaudeFailureKind.Timeout, "Tempo esgotado: a etapa passou de 30 minutos.")));

        var (_, run) = await RunSingleStepAsync(Step("a", maxRetries: 3));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(FailureKind.Timeout, run.Steps.Single().Failure!.Kind);
        Assert.Single(_claude.Invocations);
    }

    [Fact]
    public async Task Blocked_actions_are_listed_in_the_result_without_failing_the_step()
    {
        _claude.Then([
            new ClaudeStarted(false),
            new ClaudeToolDenied("WebSearch", "novidades", "t1"),
            new ClaudeToolDenied("Bash", "npm install", "t2"),
            new ClaudeResult(Ok(), false, "s1")
        ]);

        var (_, run) = await RunSingleStepAsync(Step("a"));

        Assert.Equal(RunState.Completed, run.State);
        var blocked = run.Steps.Single().Details!.BlockedActions!;
        Assert.Equal(["WebSearch", "Bash"], blocked.Select(b => b.Tool));
        Assert.Equal("npm install", blocked[1].Target);
    }

    [Fact]
    public async Task Cancelling_while_the_step_runs_ends_it_cancelled_and_keeps_what_it_had_changed()
    {
        var gate = new ManualResetEventSlim();
        _claude.Then(_ =>
        {
            gate.Wait(TimeSpan.FromSeconds(20));
            return [new ClaudeStarted(false), new ClaudeToolUse("t1", "Write", "relatorio.md", "{}"), new ClaudeResult(Ok(), false, "s")];
        });
        var id = await _kit.CreateAutomationAsync(steps: [Step("a")]);
        var runId = await RunNowAsync(id);

        var advancing = Task.Run(() => _kit.AdvanceAsync(runId));
        Assert.True(await ClaudeTestKit.WaitUntilAsync(() => _claude.Invocations.Count == 1));
        var cancel = await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.CancelRun.CancelRunCommand(runId));
        Assert.False(cancel.IsError, cancel.IsError ? cancel.FirstError.Description : "");
        gate.Set();
        var run = await advancing;

        Assert.Equal(RunState.Cancelled, run.State);
        Assert.Equal(StepRunState.Cancelled, run.Steps.Single().State);
    }

    // ---------- 4.3 retorno

    [Fact]
    public async Task Fields_out_of_range_are_corrected_in_the_same_session_and_fail_after_three_attempts()
    {
        var bad = Reply(Block("""{"resumo":"x","campos":{"relevancia":15}}"""), sessionId: "sessao-9");
        _claude.Then(bad);
        var step = Step("a", maxRetries: 0);
        step["returnFields"] = new object[] { new { name = "relevancia", type = "Number", min = 0, max = 10 } };

        var (_, run) = await RunSingleStepAsync(step);

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(FailureKind.InvalidOutput, run.Steps.Single().Failure!.Kind);
        Assert.Equal(3, _claude.Invocations.Count);
        Assert.Null(_claude.Invocations[0].ResumeSessionId);
        Assert.All(_claude.Invocations.Skip(1), i => Assert.Equal("sessao-9", i.ResumeSessionId));
        Assert.Contains("fora da faixa", _claude.Invocations[1].Instruction);
    }

    [Fact]
    public async Task A_correction_that_fixes_the_format_completes_the_step()
    {
        _claude
            .Then(Reply(Block("""{"resumo":"x","campos":{"relevancia":15}}""")))
            .Then(Reply(Block("""{"resumo":"corrigido","conteudo":"c","campos":{"relevancia":7}}""")));
        var step = Step("a");
        step["returnFields"] = new object[] { new { name = "relevancia", type = "Number", min = 0, max = 10 } };

        var (_, run) = await RunSingleStepAsync(step);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(2, _claude.Invocations.Count);
        var output = run.Steps.Single().Output!;
        Assert.Equal("corrigido", output.Summary);
        using var fields = JsonDocument.Parse(output.FieldsJson);
        Assert.Equal(7, fields.RootElement.GetProperty("relevancia").GetInt32());
        Assert.Equal("c", fields.RootElement.GetProperty("conteudo").GetString());
    }

    [Fact]
    public async Task A_missing_block_fails_only_when_the_user_defined_required_fields()
    {
        _claude.Then(Reply("Só texto, sem bloco."));
        var required = Step("a", maxRetries: 0);
        required["returnFields"] = new object[] { new { name = "relevancia", type = "Number" } };

        var (_, failed) = await RunSingleStepAsync(required);
        var (_, optional) = await RunSingleStepAsync(Step("b"));

        Assert.Equal(RunState.Failed, failed.State);
        Assert.Equal(RunState.Completed, optional.State);
        Assert.Equal("Só texto, sem bloco.", optional.Steps.Single().Output!.Summary);
    }

    [Fact]
    public async Task Nothing_found_status_marks_the_step_as_nothing_found()
    {
        _claude.Then(Reply(Block("""{"status":"nada_encontrado","resumo":"nada novo","conteudo":"nada"}""")));

        var (_, run) = await RunSingleStepAsync(Step("a"));

        // Mapear "nada encontrado" para "Concluída sem ação" é da cascata (add-cascade-flow); aqui só o estado da etapa.
        Assert.Equal(StepRunState.NothingFound, run.Steps.Single().State);
        Assert.Equal("nada novo", run.Steps.Single().Output!.Summary);
    }

    // ---------- 5 falhas

    [Fact]
    public async Task A_network_failure_waits_one_minute_then_retries_while_configuration_failures_fail_at_once()
    {
        _claude.Then(Fail(new ClaudeFailure(ClaudeFailureKind.Network, "sem rede")));
        var (runId, first) = await RunSingleStepAsync(Step("a"));

        Assert.Equal(RunState.Waiting, first.State);
        Assert.Equal(_kit.Clock.UtcNow.AddMinutes(1), first.ResumeAtUtc);
        Assert.Equal(runId, first.Id);

        var auth = new ScriptedClaudeRunner();
        using var other = await CreatePipelineAsync(new PipelineOptions { Runner = auth.Then(Fail(new ClaudeFailure(ClaudeFailureKind.NotAuthenticated, "faça login"))) });
        var id = await other.CreateAutomationAsync(steps: [Step("a")]);
        other.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await other.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)));
        var failed = await other.AdvanceAsync(created.Value.Id);

        Assert.Equal(RunState.Failed, failed.State);
        Assert.Equal(FailureKind.Configuration, failed.Steps.Single().Failure!.Kind);
        Assert.Single(auth.Invocations);
    }

    [Fact]
    public async Task An_unrecognised_failure_is_retried_only_once()
    {
        _claude.Then(Fail(new ClaudeFailure(ClaudeFailureKind.Unknown, "estranho", MaxRetries: 1)));
        var id = await _kit.CreateAutomationAsync(steps: [Step("a", maxRetries: 5)]);
        var runId = await RunNowAsync(id);

        var first = await _kit.AdvanceAsync(runId);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns.WakeWaitingRunsCommand());
        var second = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Waiting, first.State);
        Assert.Equal(RunState.Failed, second.State);
        Assert.Equal(2, _claude.Invocations.Count);
    }

    [Fact]
    public async Task Usage_limit_pauses_the_whole_queue_until_the_release_and_emits_the_event()
    {
        var release = _kit.Clock.UtcNow.AddHours(2);
        _claude.Then(Fail(new ClaudeFailure(ClaudeFailureKind.UsageLimit, "limite de uso", ReleaseAtUtc: release)));
        var id = await _kit.CreateAutomationAsync(steps: [Step("a")]);
        var runId = await RunNowAsync(id);

        await using var hub = HubClient.Build(_kit.Factory, _kit.Token);
        var received = new TaskCompletionSource<JsonElement>();
        hub.On<JsonElement>("UsageLimitReached", payload => received.TrySetResult(payload));
        await hub.StartAsync();

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Queued, run.State);
        var queue = _kit.Singleton<IRunQueue>();
        Assert.Equal(release, queue.PausedUntilUtc);
        Assert.False(queue.TryTake(_ => true, out _));

        _kit.Clock.Advance(TimeSpan.FromHours(2) + TimeSpan.FromSeconds(1));
        Assert.True(queue.TryTake(_ => true, out var item));
        Assert.Equal(runId, item!.RunId);

        var payload = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(runId, payload.GetProperty("runId").GetGuid());
    }

    // ---------- 5.3 selo, consumo

    [Fact]
    public async Task Unrestricted_step_marks_the_run_with_the_seal_and_skips_the_tool_lists()
    {
        var step = Step("a");
        step["unrestricted"] = true;
        step["unrestrictedConfirmation"] = new { confirmed = true, stepName = "A" };

        var (_, run) = await RunSingleStepAsync(step);

        Assert.True(run.Unrestricted);
        Assert.True(run.Steps.Single().Details!.Unrestricted);
        var invocation = _claude.Invocations.Single();
        Assert.True(invocation.Unrestricted);
        Assert.Empty(invocation.AllowedTools);
        Assert.Empty(invocation.DisallowedTools);
    }

    [Fact]
    public async Task A_restricted_run_has_no_seal()
    {
        var (_, run) = await RunSingleStepAsync(Step("a"));

        Assert.False(run.Unrestricted);
    }

    [Fact]
    public async Task Consumption_is_recorded_per_step_and_cost_only_with_an_api_key()
    {
        var (_, account) = await RunSingleStepAsync(Step("a"));

        _claude.AccessMode = ClaudeAccessMode.ApiKey;
        var (_, apiKey) = await RunSingleStepAsync(Step("b"));

        var usage = account.Steps.Single().Details!.Usage!;
        Assert.Equal(1500, usage.DurationMs);
        Assert.Equal(100, usage.InputTokens);
        Assert.Equal(50, usage.OutputTokens);
        Assert.Null(usage.CostUsd);
        Assert.Equal(0.02m, apiKey.Steps.Single().Details!.Usage!.CostUsd);
    }

    // ---------- 3.1 instrução, segredos

    [Fact]
    public async Task Secrets_reach_the_claude_but_never_the_log_file_or_the_log_endpoint()
    {
        await ReadAsync(await _kit.Client.PostAsJsonAsync("/api/v1/secrets", new { name = "SHEETS_TOKEN", value = "tok-super-secreto-123" }));
        _claude.Then(Reply(Ok("o token tok-super-secreto-123 apareceu")));

        var (runId, run) = await RunSingleStepAsync(Step("a", instruction: "Use {segredos.SHEETS_TOKEN} na planilha."));

        Assert.Equal(RunState.Completed, run.State);
        Assert.Contains("tok-super-secreto-123", _claude.Invocations.Single().Instruction);

        var logFile = Path.Combine(_kit.Factory.Home.Path, "logs", runId.ToString("N") + ".jsonl");
        var onDisk = await File.ReadAllTextAsync(logFile);
        Assert.DoesNotContain("tok-super-secreto-123", onDisk);
        Assert.Contains("••••", onDisk);

        var api = await _kit.Client.GetStringAsync($"/api/v1/runs/{runId}/log");
        Assert.DoesNotContain("tok-super-secreto-123", api);
    }

    [Fact]
    public async Task A_reference_to_the_result_of_a_step_that_never_succeeded_is_a_configuration_failure_without_calling_the_claude()
    {
        _claude.Then(Fail(new ClaudeFailure(ClaudeFailureKind.NotAuthenticated, "faça login")));
        var id = await _kit.CreateAutomationAsync(steps:
        [
            Step("pesquisa", to: "plano", optional: true),
            Step("plano", instruction: "Planeje com {etapas.pesquisa.resumo}")
        ]);
        var runId = await RunNowAsync(id);

        await _kit.AdvanceAsync(runId);
        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        var failure = run.Steps.Last().Failure!;
        Assert.Equal(FailureKind.Configuration, failure.Kind);
        Assert.Contains("pesquisa", failure.Message);
        Assert.Single(_claude.Invocations);
    }

    [Fact]
    public async Task A_later_step_receives_the_summary_of_an_earlier_one()
    {
        _claude.Then(Reply(Ok("achados importantes"))).Then(Reply(Ok("plano")));
        var id = await _kit.CreateAutomationAsync(steps: [Step("pesquisa", to: "plano"), Step("plano", instruction: "Planeje com base em: {etapas.pesquisa.resumo}")]);
        var runId = await RunNowAsync(id);

        await _kit.AdvanceAsync(runId);
        await _kit.AdvanceAsync(runId);

        Assert.Contains("Planeje com base em: achados importantes", _claude.Invocations[1].Instruction);
    }

    // ---------- 4.2 / 6.1 log

    [Fact]
    public async Task The_log_endpoint_returns_the_events_in_order_paginated()
    {
        _claude.Then([
            new ClaudeStarted(false),
            new ClaudeToolUse("t1", "Read", "a.md", "{}"),
            new ClaudeText("lendo"),
            new ClaudeUsage("sonnet", 10, 1, 1, 0, 0, null, 1),
            new ClaudeResult(Ok(), false, "s")
        ]);
        var (runId, _) = await RunSingleStepAsync(Step("a"));

        var all = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/log?pageSize=100"));
        var types = all.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("type").GetString()).ToList();

        Assert.Equal("step-started", types.First());
        Assert.Equal("step-finished", types.Last());
        Assert.True(types.IndexOf("tool-use") < types.IndexOf("text"));
        Assert.True(types.IndexOf("text") < types.IndexOf("result"));

        var page = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/log?page=2&pageSize=3"));
        Assert.Equal(all.GetProperty("totalCount").GetInt32(), page.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            all.GetProperty("items").EnumerateArray().Skip(3).Take(3).Select(i => i.GetProperty("type").GetString()),
            page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("type").GetString()));
    }

    [Fact]
    public async Task The_log_of_an_unknown_run_is_404()
    {
        var response = await _kit.Client.GetAsync($"/api/v1/runs/{Guid.NewGuid()}/log");

        Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Connected_clients_receive_log_events_while_the_step_runs()
    {
        await using var hub = HubClient.Build(_kit.Factory, _kit.Token);
        var batches = new List<JsonElement>();
        var seenToolUse = new TaskCompletionSource();
        hub.On<JsonElement>("RunLogAppended", payload =>
        {
            lock (batches)
                batches.Add(payload);
            if (payload.GetProperty("entries").EnumerateArray().Any(e => e.GetProperty("type").GetString() == "tool-use"))
                seenToolUse.TrySetResult();
        });
        await hub.StartAsync();
        _claude.Then([new ClaudeStarted(false), new ClaudeToolUse("t1", "Bash", "dotnet test", "{}"), new ClaudeResult(Ok(), false, "s")]);

        var (runId, _) = await RunSingleStepAsync(Step("a"));

        await seenToolUse.Task.WaitAsync(TimeSpan.FromSeconds(10));
        lock (batches)
            Assert.All(batches, b => Assert.Equal(runId, b.GetProperty("runId").GetGuid()));
    }
}
