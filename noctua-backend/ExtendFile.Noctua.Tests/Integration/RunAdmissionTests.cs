using System.Net.Http.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Admissão: versão fixa, política de sobreposição, "executar agora" e execução de teste (RN-A06, RN-A08, RN-G08, RN-G09).</summary>
public class RunAdmissionTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync() => _kit = await CreateAsync();

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private Task<ErrorOr.ErrorOr<ExtendFile.Noctua.Application.Modules.Execution.Responses.RunResponse>> RunNowAsync(Guid id, Dictionary<string, string>? variables = null)
        => _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(variables)));

    [Fact]
    public async Task Run_now_queues_a_manual_run_on_the_registered_version()
    {
        var id = await _kit.CreateAutomationAsync();

        var result = await RunNowAsync(id);

        Assert.False(result.IsError);
        var run = result.Value;
        Assert.Equal(RunState.Queued, run.State);
        Assert.Equal(TriggerKind.Manual, run.Trigger);
        Assert.False(run.IsTest);
        Assert.Equal(1, run.AutomationVersion);
        Assert.Equal("pesquisa", run.NextStepKey);
        Assert.Equal(FakeClock.DefaultNow, run.ScheduledAtUtc);
        Assert.Equal(run.Id, Assert.Single(_kit.Singleton<IRunQueue>().Snapshot()).RunId);
    }

    [Fact]
    public async Task Run_now_variables_override_the_defaults_only_for_that_run()
    {
        var id = await _kit.CreateAutomationAsync(
            steps: [Step("pesquisa", "Pesquise {app}.")], variables: [new { name = "app", defaultValue = "Kerdos" }]);

        var first = (await RunNowAsync(id, new() { ["app"] = "Kerdos Mobile" })).Value;
        await _kit.AdvanceAsync(first.Id);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = (await RunNowAsync(id)).Value;
        await _kit.AdvanceAsync(second.Id);

        Assert.Equal("Kerdos Mobile", Assert.Single(first.Variables).Value);
        Assert.Equal("Kerdos Mobile", _kit.Executor.Calls[0].Variables["app"]);
        Assert.Equal("Kerdos", _kit.Executor.Calls[1].Variables["app"]);
    }

    [Fact]
    public async Task Run_now_rejects_unknown_variables_and_inactive_automations()
    {
        var active = await _kit.CreateAutomationAsync();
        var draft = await _kit.CreateAutomationAsync(activate: false);

        var unknown = await RunNowAsync(active, new() { ["nao_existe"] = "x" });
        var inactive = await RunNowAsync(draft);

        Assert.Equal("variables.nao_existe", unknown.FirstError.Code);
        Assert.Equal("Run.AutomationNotActive", inactive.FirstError.Code);
        Assert.Equal(ErrorOr.ErrorType.NotFound, (await RunNowAsync(Guid.NewGuid())).FirstError.Type);
    }

    [Fact]
    public async Task Skip_policy_records_a_skipped_run_with_the_reason()
    {
        var id = await _kit.CreateAutomationAsync(settings: new { overlapPolicy = "Skip" });
        var first = (await RunNowAsync(id)).Value;
        await _kit.AdvanceAsync(first.Id);
        _kit.Executor.Hold("plano");
        // Segunda etapa presa: a primeira execução segue Em andamento.
        var running = Task.Run(() => _kit.AdvanceAsync(first.Id));
        await _kit.Executor.WaitForCallAsync("plano");

        var second = (await RunNowAsync(id)).Value;

        Assert.Equal(RunState.Skipped, second.State);
        Assert.Equal("execução anterior em andamento", second.Reason);
        Assert.DoesNotContain(_kit.Singleton<IRunQueue>().Snapshot(), q => q.RunId == second.Id);

        _kit.Executor.Release("plano");
        await running;
    }

    [Fact]
    public async Task Queue_policy_keeps_both_runs_and_orders_the_new_one_after_the_previous()
    {
        var id = await _kit.CreateAutomationAsync(settings: new { overlapPolicy = "Queue" });
        var first = (await RunNowAsync(id)).Value;
        _kit.Clock.Advance(TimeSpan.FromSeconds(5));

        var second = (await RunNowAsync(id)).Value;

        Assert.Equal(RunState.Queued, second.State);
        Assert.Equal([first.Id, second.Id], _kit.Singleton<IRunQueue>().Snapshot().Select(q => q.RunId));
    }

    [Fact]
    public async Task Cancel_previous_policy_cancels_the_existing_run_and_admits_the_new_one()
    {
        var id = await _kit.CreateAutomationAsync(settings: new { overlapPolicy = "CancelPrevious" });
        _kit.Resolver.WaitAfter = ("pesquisa", TimeSpan.FromHours(1));
        var first = (await RunNowAsync(id)).Value;
        await _kit.AdvanceAsync(first.Id);
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(first.Id));

        var second = (await RunNowAsync(id)).Value;

        var cancelled = await _kit.GetRunAsync(first.Id);
        Assert.Equal(RunState.Cancelled, cancelled.State);
        Assert.Equal("substituída por nova execução", cancelled.Reason);
        Assert.Equal(RunState.Queued, second.State);
        Assert.Equal(second.Id, Assert.Single(_kit.Singleton<IRunQueue>().Snapshot()).RunId);
    }

    [Fact]
    public async Task Test_run_of_a_draft_without_triggers_is_marked_as_test_and_keeps_the_draft()
    {
        var id = await _kit.CreateAutomationAsync(triggers: [], activate: false);

        var result = await _kit.SendAsync(new RunTestCommand(id, new RunAutomationRequest()));

        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        Assert.True(result.Value.IsTest);
        Assert.Equal(RunState.Queued, result.Value.State);
        Assert.Equal("Draft", await _kit.AutomationStatusAsync(id));

        await _kit.AdvanceAsync(result.Value.Id);
        Assert.Equal("pesquisa", _kit.Executor.CalledKeys[0]);
    }

    [Fact]
    public async Task Test_run_is_refused_when_the_draft_has_other_activation_problems_or_is_not_a_draft()
    {
        var incomplete = await _kit.CreateAutomationAsync(steps: [Step("a", instruction: " ")], triggers: [], activate: false);
        var active = await _kit.CreateAutomationAsync();

        var problems = await _kit.SendAsync(new RunTestCommand(incomplete, new RunAutomationRequest()));
        var notDraft = await _kit.SendAsync(new RunTestCommand(active, new RunAutomationRequest()));

        Assert.True(problems.IsError);
        Assert.Contains(problems.Errors, e => e.Code.StartsWith("steps[0]"));
        Assert.DoesNotContain(problems.Errors, e => e.Code == "triggers");
        Assert.Equal("Run.TestOnlyDraft", notDraft.FirstError.Code);
    }

    [Fact]
    public async Task Run_keeps_the_version_it_was_admitted_with_when_the_automation_is_edited()
    {
        var id = await _kit.CreateAutomationAsync(
            name: "Edição", steps: [Step("pesquisa", "Versão UM.")], settings: new { overlapPolicy = "Queue" });
        var before = (await RunNowAsync(id)).Value;

        // Edita a automação (versão 2) enquanto a execução da versão 1 espera na fila.
        var document = await _kit.GetAutomationAsync(id);
        var edited = new Dictionary<string, object?>
        {
            ["name"] = "Edição",
            ["destination"] = new { kind = "Board", id = document.GetProperty("definition").GetProperty("destination").GetProperty("id").GetGuid() },
            ["steps"] = new object[] { Step("pesquisa", "Versão DOIS.") },
            ["triggers"] = new object[] { new { schedule = new { type = "Manual" } } },
            ["settings"] = new { overlapPolicy = "Queue" }
        };
        await ReadAsync(await _kit.Client.PutAsJsonAsync($"/api/v1/automations/{id}", edited));
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var after = (await RunNowAsync(id)).Value;

        await _kit.AdvanceAsync(before.Id);
        await _kit.AdvanceAsync(after.Id);

        Assert.Equal(1, before.AutomationVersion);
        Assert.Equal(2, after.AutomationVersion);
        Assert.Equal("Versão UM.", _kit.Executor.Calls[0].Step.Instruction);
        Assert.Equal("Versão DOIS.", _kit.Executor.Calls[1].Step.Instruction);
    }
}
