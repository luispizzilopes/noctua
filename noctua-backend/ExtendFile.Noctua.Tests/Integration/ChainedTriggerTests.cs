using System.Net.Http.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.CancelRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Gatilho encadeado (RN-S11): a automação de origem termina e a encadeada é admitida com o resultado em <c>{origem.*}</c>.</summary>
public class ChainedTriggerTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private static object FoundIsTrue => new { kind = "Field", field = "encontrou", @operator = "Equals", value = "true" };
    private static object OnStatus(string status) => new { kind = "Status", status };

    private static object Chained(Guid source, object? condition = null)
        => new { schedule = new { type = "Chained", sourceAutomationId = source, chainCondition = condition } };

    private async Task<Guid> SourceAsync(string name = "Pesquisa") => await _kit.CreateAutomationAsync(name, steps: [Step("pesquisa")]);

    private Task<Guid> ChainedAsync(Guid source, object? condition, string name = "Plano", bool activate = true)
        => _kit.CreateAutomationAsync(name, steps: [Step("plano")], triggers: [Chained(source, condition)], activate: activate);

    private async Task<RunResponse> FinishSourceAsync(Guid source, StepOutcome? outcome = null)
    {
        if (outcome is not null)
            _kit.Executor.Script("pesquisa", outcome);

        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new RunNowCommand(source, new RunAutomationRequest(null)));
        return await _kit.AdvanceAsync(created.Value.Id);
    }

    private async Task<IReadOnlyList<RunResponse>> RunsOfAsync(Guid automationId)
    {
        var page = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs?automationId={automationId}&pageSize=100"));
        var runs = new List<RunResponse>();
        foreach (var item in page.GetProperty("items").EnumerateArray())
            runs.Add(await _kit.GetRunAsync(item.GetProperty("id").GetGuid()));
        return runs;
    }

    private static StepOutcome Found(bool value, string summary = "Achei 2 features.")
        => StepOutcome.Succeeded(new StepOutput(summary, $$"""{"encontrou":{{(value ? "true" : "false")}},"quantidade":2,"lista":["a","b"]}"""));

    // ---------- admissão e variáveis

    [Fact]
    public async Task A_true_condition_admits_the_chained_automation_with_the_origin_result()
    {
        var source = await SourceAsync();
        var plan = await ChainedAsync(source, FoundIsTrue);

        var origin = await FinishSourceAsync(source, Found(true));

        Assert.Equal(RunState.Completed, origin.State);
        var chained = Assert.Single(await RunsOfAsync(plan));
        Assert.Equal((RunState.Queued, TriggerKind.Chained, origin.Id), (chained.State, chained.Trigger, chained.OriginRunId));
        Assert.NotNull(chained.TriggerId);
        Assert.False(chained.IsTest);
        Assert.Equal("Achei 2 features.", chained.Variables["origem.resumo"]);
        Assert.Equal("Completed", chained.Variables["origem.estado"]);
        Assert.Equal("true", chained.Variables["origem.campos.encontrou"]);
        Assert.Equal("2", chained.Variables["origem.campos.quantidade"]);
        Assert.Equal("""["a","b"]""", chained.Variables["origem.campos.lista"]);
    }

    [Fact]
    public async Task The_chained_step_receives_the_origin_variables()
    {
        var source = await SourceAsync();
        var plan = await ChainedAsync(source, FoundIsTrue);
        await FinishSourceAsync(source, Found(true, "Achei algo."));

        await _kit.AdvanceAsync((await RunsOfAsync(plan)).Single().Id);

        var request = _kit.Executor.Calls.Single(c => c.Step.Key == "plano");
        Assert.Equal("Achei algo.", request.Variables["origem.resumo"]);
    }

    [Fact]
    public async Task A_false_condition_admits_nothing()
    {
        var source = await SourceAsync();
        var plan = await ChainedAsync(source, FoundIsTrue);

        await FinishSourceAsync(source, Found(false));

        Assert.Empty(await RunsOfAsync(plan));
    }

    [Fact]
    public async Task A_source_that_ended_completed_without_action_does_not_chain_on_a_result_condition()
    {
        var research = Step("pesquisa");
        research["returnFields"] = new object[] { new { name = "encontrou", type = "Boolean" } };
        research["links"] = new object[] { new { to = "extra", condition = new { kind = "Field", field = "encontrou", @operator = "Equals", value = "true" } } };
        var source = await _kit.CreateAutomationAsync("Pesquisa", steps: [research, Step("extra")]);
        var plan = await ChainedAsync(source, FoundIsTrue);

        var origin = await FinishSourceAsync(source, Found(false));

        Assert.Equal(RunState.CompletedWithoutAction, origin.State);
        Assert.Empty(await RunsOfAsync(plan));
    }

    [Fact]
    public async Task Without_a_condition_the_chained_automation_always_runs_after_the_origin_finishes()
    {
        var source = await SourceAsync();
        var plan = await ChainedAsync(source, condition: null);

        await FinishSourceAsync(source);

        Assert.Single(await RunsOfAsync(plan));
    }

    // ---------- condição por estado

    [Fact]
    public async Task A_status_condition_follows_the_final_state_of_the_origin()
    {
        var source = await _kit.CreateAutomationAsync("Pesquisa", steps: [Step("pesquisa", maxRetries: 0)]);
        var onSuccess = await ChainedAsync(source, OnStatus("Success"), "Ao dar certo");
        var onFailure = await ChainedAsync(source, OnStatus("Failure"), "Ao falhar");

        var origin = await FinishSourceAsync(source, StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou")));

        Assert.Equal(RunState.Failed, origin.State);
        Assert.Empty(await RunsOfAsync(onSuccess));
        var failure = Assert.Single(await RunsOfAsync(onFailure));
        Assert.Equal("Failed", failure.Variables["origem.estado"]);
        Assert.Equal("quebrou", failure.Variables["origem.resumo"]);
    }

    [Fact]
    public async Task A_status_condition_matches_success_when_the_origin_completed()
    {
        var source = await SourceAsync();
        var onSuccess = await ChainedAsync(source, OnStatus("Success"));

        await FinishSourceAsync(source);

        Assert.Single(await RunsOfAsync(onSuccess));
    }

    // ---------- o que não encadeia

    [Fact]
    public async Task A_test_run_of_the_origin_never_chains()
    {
        var source = await _kit.CreateAutomationAsync("Pesquisa", steps: [Step("pesquisa")], activate: false);
        var plan = await ChainedAsync(source, condition: null);

        var test = await _kit.SendAsync(new RunTestCommand(source, new RunAutomationRequest()));
        Assert.False(test.IsError, test.IsError ? test.FirstError.Description : "");
        var finished = await _kit.AdvanceAsync(test.Value.Id);

        Assert.True(finished.IsTest);
        Assert.Equal(RunState.Completed, finished.State);
        Assert.Empty(await RunsOfAsync(plan));
    }

    [Fact]
    public async Task A_cancelled_origin_does_not_chain()
    {
        var source = await SourceAsync();
        var plan = await ChainedAsync(source, condition: null);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new RunNowCommand(source, new RunAutomationRequest(null)));

        await _kit.SendAsync(new CancelRunCommand(created.Value.Id));

        Assert.Equal(RunState.Cancelled, await _kit.StateOfAsync(created.Value.Id));
        Assert.Empty(await RunsOfAsync(plan));
    }

    [Fact]
    public async Task A_paused_chained_automation_is_not_admitted()
    {
        var source = await SourceAsync();
        var plan = await ChainedAsync(source, condition: null);
        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/automations/{plan}/pause", null));

        await FinishSourceAsync(source);

        Assert.Empty(await RunsOfAsync(plan));
    }

    [Fact]
    public async Task Every_active_automation_chained_to_the_same_origin_is_admitted()
    {
        var source = await SourceAsync();
        var first = await ChainedAsync(source, condition: null, "Plano A");
        var second = await ChainedAsync(source, condition: null, "Plano B");

        await FinishSourceAsync(source);

        Assert.Single(await RunsOfAsync(first));
        Assert.Single(await RunsOfAsync(second));
    }

    [Fact]
    public async Task A_chain_continues_through_a_third_automation()
    {
        var source = await SourceAsync();
        var middle = await ChainedAsync(source, condition: null, "Plano");
        var last = await _kit.CreateAutomationAsync("Resumo", steps: [Step("resumo")], triggers: [Chained(middle)]);

        await FinishSourceAsync(source);
        var middleRun = (await RunsOfAsync(middle)).Single();
        await _kit.AdvanceAsync(middleRun.Id);

        var tail = Assert.Single(await RunsOfAsync(last));
        Assert.Equal(middleRun.Id, tail.OriginRunId);
    }

    // ---------- pergunta em linguagem natural

    [Fact]
    public async Task A_natural_language_chain_condition_asks_the_claude_with_the_origin_result()
    {
        using var kit = await CreatePipelineAsync(new PipelineOptions
        {
            FakeExecutor = true,
            Claude = new FakeClaudeOptions { Fixtures = ["condicao-sim.jsonl"] }
        });
        if (kit.Claude is null) return;
        var source = await kit.CreateAutomationAsync("Pesquisa", steps: [Step("pesquisa")]);
        var question = new { kind = "NaturalLanguage", question = "a pesquisa achou algo útil?" };
        var plan = await kit.CreateAutomationAsync("Plano", steps: [Step("plano")], triggers: [Chained(source, question)]);
        kit.Executor.Script("pesquisa", Found(true, "Achei uma feature útil."));
        kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await kit.SendAsync(new RunNowCommand(source, new RunAutomationRequest(null)));

        await kit.AdvanceAsync(created.Value.Id);

        var page = await ReadAsync(await kit.Client.GetAsync($"/api/v1/runs?automationId={plan}"));
        Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(1, kit.Claude.CallCount);
        Assert.Contains("a pesquisa achou algo útil?", kit.Claude.StandardInput);
        Assert.Contains("Achei uma feature útil.", kit.Claude.StandardInput);
    }
}
