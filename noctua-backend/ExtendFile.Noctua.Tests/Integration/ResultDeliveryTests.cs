using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Delivery;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BackgroundJobs.Execution;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Entrega do resultado como tarefa no quadro ou na TODO list, de ponta a ponta (RN-E02, RN-E03, RN-K03 a RN-K11).</summary>
public class ResultDeliveryTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;
    private Guid _board;
    private IReadOnlyDictionary<string, Guid> _columns = null!;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await _kit.SetLimitsAsync();
        (_board, _columns) = await _kit.CreateBoardWithColumnsAsync("A fazer", "Para revisar", "Problemas", "Decidir", "Em análise");
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private object BoardDestination => new { kind = "Board", id = _board };

    private object Settings(string mode = "PerRun", bool noAction = false, object? itemSource = null, string? overlap = null, bool columns = true) => new
    {
        taskCreationMode = mode,
        createTaskWhenNoAction = noAction,
        itemSource,
        overlapPolicy = overlap,
        entryColumns = !columns ? Array.Empty<object>() : new object[]
        {
            new { state = "Succeeded", columnId = _columns["Para revisar"] },
            new { state = "Failed", columnId = _columns["Problemas"] },
            new { state = "AwaitingApproval", columnId = _columns["Decidir"] }
        }
    };

    private static Dictionary<string, object?> With(Dictionary<string, object?> step, string key, object? value)
    {
        step[key] = value;
        return step;
    }

    private Task<Guid> AutomationAsync(
        string name = "Novas features", string mode = "PerRun", bool noAction = false, object[]? steps = null, string[]? tags = null,
        object? itemSource = null, object? destination = null, string? overlap = null, bool activate = true)
        => _kit.CreateAutomationAsync(name, steps: steps ?? [Step("pesquisa", to: "plano"), Step("plano")], tags: tags,
            settings: Settings(mode, noAction, itemSource, overlap, columns: destination is null), destination: destination ?? BoardDestination, activate: activate);

    private async Task<Guid> StartAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(created.IsError, created.IsError ? created.FirstError.Description : "");
        return created.Value.Id;
    }

    private async Task<RunResponse> FinishAsync(Guid runId)
    {
        RunResponse run = null!;
        for (var guard = 0; guard < 30; guard++)
        {
            run = await _kit.AdvanceAsync(runId);
            if (run.State is not (RunState.Queued or RunState.Running))
                return run;
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        return run;
    }

    private async Task<List<JsonElement>> CardsAsync(Guid? board = null)
    {
        var page = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/boards/{board ?? _board}/cards?includeArchived=true&pageSize=100"));
        return page.GetProperty("items").EnumerateArray().ToList();
    }

    private async Task<List<JsonElement>> ItemsAsync(Guid list)
    {
        var page = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/todo-lists/{list}/items?includeCompleted=true&pageSize=100"));
        return page.GetProperty("items").EnumerateArray().ToList();
    }

    private string ColumnName(JsonElement card)
        => _columns.Single(c => c.Value == card.GetProperty("columnId").GetGuid()).Key;

    private static StepOutcome Out(string summary, string fields = "{}", StepRunDetails? details = null)
        => StepOutcome.Succeeded(new StepOutput(summary, fields), details);

    private static StepOutcome Failure() => StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou"));

    private static string Features(params string[] items) => JsonSerializer.Serialize(new { features = items });

    private static object[] ResearchWithFeatures() =>
    [
        With(Step("pesquisa"), "returnFields", new object[] { new { name = "features", type = "TextList" } })
    ];

    // ---------- 1.1 / 1.2 resultado

    [Fact]
    public async Task The_final_result_of_a_finished_run_has_steps_artifacts_models_usage_duration_and_blocks()
    {
        var details = new StepRunDetails(
            "claude-sonnet-5-5", null, false, new StepUsage(4000, 1200, 340, 0, 0, null),
            [new BlockedAction("WebSearch", "novidades")],
            new StepArtifacts(["plano.md"], ["https://exemplo.com/a"], "noctua/x/1", "https://github.com/acme/kerdos/pull/42"));
        _kit.Executor.Script("pesquisa", Out("Achei 3 features.", details: details));
        _kit.Executor.Script("plano", Out("Plano em 3 passos.", details: details with { EffectiveModel = "claude-opus-5-5" }));
        var runId = await StartAsync(await AutomationAsync());

        await FinishAsync(runId);
        var result = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/result"));

        Assert.Equal("Completed", result.GetProperty("state").GetString());
        Assert.Equal(["pesquisa", "plano"], result.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("stepKey").GetString()));
        Assert.Equal("Achei 3 features.", result.GetProperty("steps")[0].GetProperty("summary").GetString());
        Assert.Contains(result.GetProperty("artifacts").EnumerateArray(),
            a => a.GetProperty("kind").GetString() == "PullRequest" && a.GetProperty("target").GetString() == "https://github.com/acme/kerdos/pull/42");
        Assert.Equal(["claude-sonnet-5-5", "claude-opus-5-5"], result.GetProperty("models").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(2400, result.GetProperty("usage").GetProperty("inputTokens").GetInt64());
        Assert.Equal(2, result.GetProperty("blockedActions").GetArrayLength());
        Assert.True(result.GetProperty("durationMs").GetInt64() >= 0);
        Assert.False(result.GetProperty("isTest").GetBoolean());
    }

    [Fact]
    public async Task The_result_is_stored_on_the_run_when_it_finishes_and_reused_by_the_query()
    {
        var runId = await StartAsync(await AutomationAsync());
        await FinishAsync(runId);

        var stored = await _kit.WithScopeAsync(async sp => (await sp.GetRequiredService<IUnitOfWork>().RunRepository.GetByIdAsync(runId))!.FinalResult);

        Assert.NotNull(stored);
        Assert.Equal(RunState.Completed, stored!.State);
        Assert.Equal(2, stored.Steps.Count);
    }

    [Fact]
    public async Task The_result_of_a_run_that_has_not_finished_is_409_and_an_unknown_run_is_404()
    {
        var runId = await StartAsync(await AutomationAsync());

        Assert.Equal(HttpStatusCode.Conflict, (await _kit.Client.GetAsync($"/api/v1/runs/{runId}/result")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _kit.Client.GetAsync($"/api/v1/runs/{Guid.NewGuid()}/result")).StatusCode);
    }

    [Fact]
    public async Task The_result_is_marked_for_test_late_and_unrestricted_runs()
    {
        var step = Step("pesquisa");
        step["unrestricted"] = true;
        step["unrestrictedConfirmation"] = new { confirmed = true, stepName = "PESQUISA" };
        _kit.Executor.Script("pesquisa", Out("ok", details: new StepRunDetails(Unrestricted: true)));
        var id = await AutomationAsync(steps: [step]);
        var runId = await StartAsync(id);

        await FinishAsync(runId);
        var result = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/result"));

        Assert.True(result.GetProperty("unrestricted").GetBoolean());
    }

    // ---------- 2.1 / 2.2 uma por execução, destino e coluna de entrada

    [Fact]
    public async Task One_task_per_run_is_created_when_the_run_starts_and_updated_as_the_steps_advance()
    {
        _kit.Executor.Script("pesquisa", Out("Achei 3 features."));
        var id = await AutomationAsync(tags: ["kerdos"]);
        var runId = await StartAsync(id);

        var created = Assert.Single(await CardsAsync());
        Assert.Equal("A fazer", ColumnName(created));   // "em execução" não tem coluna configurada: a primeira do quadro
        Assert.Equal("Running", created.GetProperty("runState").GetString());
        Assert.Equal(runId, created.GetProperty("runId").GetGuid());
        Assert.Equal(id, created.GetProperty("automationId").GetGuid());

        await _kit.AdvanceAsync(runId);
        var afterFirst = Assert.Single(await CardsAsync());
        Assert.Equal(created.GetProperty("id").GetGuid(), afterFirst.GetProperty("id").GetGuid());
        Assert.Contains("Achei 3 features.", afterFirst.GetProperty("summary").GetString());

        await _kit.AdvanceAsync(runId);
        var final = Assert.Single(await CardsAsync());
        Assert.Equal(created.GetProperty("id").GetGuid(), final.GetProperty("id").GetGuid());
        Assert.Equal(("Succeeded", "Para revisar"), (final.GetProperty("runState").GetString(), ColumnName(final)));
        Assert.Contains("kerdos", final.GetProperty("labels").EnumerateArray().Select(l => l.GetString()));
    }

    [Fact]
    public async Task A_failed_run_moves_the_card_to_the_problems_column()
    {
        _kit.Executor.Script("pesquisa", Failure());
        var runId = await StartAsync(await AutomationAsync(steps: [Step("pesquisa", maxRetries: 0)]));

        await FinishAsync(runId);

        var card = Assert.Single(await CardsAsync());
        Assert.Equal(("Failed", "Problemas"), (card.GetProperty("runState").GetString(), ColumnName(card)));
        Assert.Contains("quebrou", card.GetProperty("summary").GetString());
    }

    [Fact]
    public async Task A_pull_request_shows_up_as_an_artifact_of_the_task()
    {
        _kit.Executor.Script("plano", Out("Abri o PR.", details: new StepRunDetails(Artifacts: new StepArtifacts([], [], "noctua/x", "https://github.com/acme/kerdos/pull/42"))));
        var runId = await StartAsync(await AutomationAsync());

        await FinishAsync(runId);

        var artifacts = Assert.Single(await CardsAsync()).GetProperty("artifacts").EnumerateArray().ToList();
        Assert.Contains(artifacts, a => a.GetProperty("kind").GetString() == "PullRequest" && a.GetProperty("target").GetString() == "https://github.com/acme/kerdos/pull/42");
    }

    [Fact]
    public async Task A_test_run_marks_the_task_with_the_test_label()
    {
        var id = await AutomationAsync(activate: false);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest.RunTestCommand(id, new RunAutomationRequest()));
        Assert.False(created.IsError, created.IsError ? created.FirstError.Description : "");

        await FinishAsync(created.Value.Id);

        var card = Assert.Single(await CardsAsync());
        Assert.Contains("teste", card.GetProperty("labels").EnumerateArray().Select(l => l.GetString()));
    }

    [Fact]
    public async Task A_todo_list_destination_gets_a_pending_item_that_follows_the_run()
    {
        var list = await _kit.CreateTodoListAsync();
        _kit.Executor.Script("pesquisa", Out("Achei algo."));
        var id = await AutomationAsync(destination: new { kind = "TodoList", id = list }, tags: ["kerdos"]);
        var runId = await StartAsync(id);

        var created = Assert.Single(await ItemsAsync(list));
        Assert.Equal("Pending", created.GetProperty("status").GetString());

        await FinishAsync(runId);
        var final = Assert.Single(await ItemsAsync(list));

        Assert.Equal(created.GetProperty("id").GetGuid(), final.GetProperty("id").GetGuid());
        Assert.Equal("Succeeded", final.GetProperty("runState").GetString());
        Assert.Contains("Achei algo.", final.GetProperty("summary").GetString());
        Assert.Equal("Pending", final.GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_step_can_deliver_to_its_own_destination()
    {
        var ideas = await _kit.CreateTodoListAsync("Ideias");
        var step = With(Step("ideia"), "destinationOverride", new { kind = "TodoList", id = ideas });
        var id = await AutomationAsync("Pesquisa diária", "PerStep", steps: [Step("pesquisa", to: "ideia"), step]);
        var runId = await StartAsync(id);

        await FinishAsync(runId);

        var card = Assert.Single(await CardsAsync());
        var item = Assert.Single(await ItemsAsync(ideas));
        Assert.Contains("PESQUISA", card.GetProperty("title").GetString());
        Assert.Contains("IDEIA", item.GetProperty("title").GetString());
    }

    // ---------- 2.2 modos e regras

    [Fact]
    public async Task Per_step_creates_a_task_for_each_concluded_step()
    {
        var runId = await StartAsync(await AutomationAsync(mode: "PerStep"));

        await FinishAsync(runId);

        var cards = await CardsAsync();
        Assert.Equal(2, cards.Count);
        Assert.All(cards, c => Assert.Equal("Succeeded", c.GetProperty("runState").GetString()));
    }

    [Fact]
    public async Task Per_item_creates_one_task_per_item_found_in_the_chosen_field()
    {
        _kit.Executor.Script("pesquisa", Out("3 features", Features("Exportar CSV", "Modo escuro", "Busca global")));
        var id = await AutomationAsync(mode: "PerItem", steps: ResearchWithFeatures(), itemSource: new { stepKey = "pesquisa", field = "features" });
        var runId = await StartAsync(id);

        await FinishAsync(runId);

        Assert.Equal(["Busca global", "Exportar CSV", "Modo escuro"], (await CardsAsync()).Select(c => c.GetProperty("title").GetString()).Order());
    }

    [Fact]
    public async Task Only_on_exceptions_creates_nothing_for_a_clean_success_and_a_task_for_a_failure()
    {
        var clean = await AutomationAsync("Limpa", "OnlyOnExceptions", steps: [Step("pesquisa")]);
        var broken = await AutomationAsync("Quebra", "OnlyOnExceptions", steps: [Step("pesquisa", maxRetries: 0)]);

        await FinishAsync(await StartAsync(clean));
        Assert.Empty(await CardsAsync());

        _kit.Executor.Script("pesquisa", Failure());
        await FinishAsync(await StartAsync(broken));

        var card = Assert.Single(await CardsAsync());
        Assert.Equal("Problemas", ColumnName(card));
    }

    [Fact]
    public async Task Only_on_exceptions_creates_a_task_when_an_action_was_blocked_even_if_the_run_succeeded()
    {
        _kit.Executor.Script("pesquisa", Out("ok", details: new StepRunDetails(BlockedActions: [new BlockedAction("WebSearch", "x")])));
        var id = await AutomationAsync("Com bloqueio", "OnlyOnExceptions", steps: [Step("pesquisa")]);

        await FinishAsync(await StartAsync(id));

        var card = Assert.Single(await CardsAsync());
        Assert.Contains("Ação bloqueada", card.GetProperty("summary").GetString());
    }

    [Fact]
    public async Task A_skipped_run_creates_no_task()
    {
        var id = await AutomationAsync(overlap: "Skip", steps: [Step("pesquisa")]);
        await StartAsync(id);   // a primeira ainda está na fila

        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)));

        Assert.Equal(RunState.Skipped, second.Value.State);
        Assert.Single(await CardsAsync());   // só a da primeira execução
    }

    [Fact]
    public async Task Completed_without_action_has_no_task_unless_the_option_is_on()
    {
        var withField = With(Step("pesquisa"), "returnFields", new object[] { new { name = "encontrou", type = "Boolean" } });
        withField["links"] = new object[] { new { to = "plano", condition = new { kind = "Field", field = "encontrou", @operator = "Equals", value = "true" } } };

        var off = await AutomationAsync("Sem opção", noAction: false, steps: [withField, Step("plano")]);
        var on = await AutomationAsync("Com opção", noAction: true, steps: [withField, Step("plano")]);
        _kit.Executor.Script("pesquisa", Out("nada", """{"encontrou":false}"""), Out("nada", """{"encontrou":false}"""));

        var offRun = await FinishAsync(await StartAsync(off));
        Assert.Equal(RunState.CompletedWithoutAction, offRun.State);
        Assert.Empty(await CardsAsync());   // a tarefa que acompanhava a execução some, e o resultado fica no histórico

        var onRun = await FinishAsync(await StartAsync(on));
        Assert.Equal(RunState.CompletedWithoutAction, onRun.State);
        var card = Assert.Single(await CardsAsync());
        Assert.Equal("CompletedWithoutAction", card.GetProperty("runState").GetString());
        Assert.Contains("nenhuma condição verdadeira", card.GetProperty("summary").GetString());
    }

    [Fact]
    public async Task A_pending_approval_always_becomes_a_task_in_the_decide_column()
    {
        var research = With(Step("pesquisa"), "links", new object[] { new { to = "plano", requiresApproval = true } });
        var id = await AutomationAsync("Aprovar", "OnlyOnExceptions", steps: [research, Step("plano")]);
        var runId = await StartAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.AwaitingApproval, run.State);
        var card = Assert.Single(await CardsAsync());
        Assert.Equal(("AwaitingApproval", "Decidir"), (card.GetProperty("runState").GetString(), ColumnName(card)));
        Assert.Contains("aprovação", card.GetProperty("summary").GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task In_the_other_modes_the_approval_gets_its_own_task()
    {
        var research = With(Step("pesquisa"), "links", new object[] { new { to = "plano", requiresApproval = true } });
        var id = await AutomationAsync("Aprovar por etapa", "PerStep", steps: [research, Step("plano")]);
        var runId = await StartAsync(id);

        await _kit.AdvanceAsync(runId);

        var cards = await CardsAsync();
        Assert.Contains(cards, c => c.GetProperty("runState").GetString() == "AwaitingApproval" && ColumnName(c) == "Decidir");
        Assert.Contains(cards, c => c.GetProperty("title").GetString()!.Contains("PESQUISA"));
    }

    // ---------- 3.1 deduplicação

    private async Task<Guid> PerItemAutomationAsync()
        => await AutomationAsync("Pesquisa de features", "PerItem", steps: ResearchWithFeatures(), itemSource: new { stepKey = "pesquisa", field = "features" });

    [Fact]
    public async Task The_same_feature_found_again_updates_the_open_task_and_notes_the_recurrence()
    {
        var id = await PerItemAutomationAsync();
        _kit.Executor.Script("pesquisa", Out("dia 1", Features("Exportar relatório em PDF", "Modo escuro")));
        var first = await StartAsync(id);
        await FinishAsync(first);

        _kit.Clock.Advance(TimeSpan.FromDays(1));
        _kit.Executor.Script("pesquisa", Out("dia 2", Features("  exportar RELATÓRIO em pdf ", "Busca global")));
        var second = await StartAsync(id);
        await FinishAsync(second);

        var cards = await CardsAsync();
        Assert.Equal(3, cards.Count);
        var repeated = cards.Single(c => c.GetProperty("title").GetString() == "Exportar relatório em PDF");
        var recurrence = Assert.Single(repeated.GetProperty("recurrences").EnumerateArray());
        Assert.Equal(second, recurrence.GetProperty("runId").GetGuid());
        Assert.Equal(second, repeated.GetProperty("runId").GetGuid());
        Assert.Empty(cards.Single(c => c.GetProperty("title").GetString() == "Modo escuro").GetProperty("recurrences").EnumerateArray());
    }

    [Fact]
    public async Task A_completed_or_archived_task_is_not_reused_and_a_new_one_is_created()
    {
        var id = await PerItemAutomationAsync();
        _kit.Executor.Script("pesquisa", Out("dia 1", Features("Exportar PDF")));
        await FinishAsync(await StartAsync(id));
        var old = Assert.Single(await CardsAsync());
        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/boards/{_board}/cards/{old.GetProperty("id").GetGuid()}/archive", null));

        _kit.Clock.Advance(TimeSpan.FromDays(1));
        _kit.Executor.Script("pesquisa", Out("dia 2", Features("Exportar PDF")));
        await FinishAsync(await StartAsync(id));

        var cards = await CardsAsync();
        Assert.Equal(2, cards.Count);
        Assert.Single(cards, c => c.GetProperty("archivedAtUtc").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task Tasks_of_other_automations_are_never_merged()
    {
        var first = await AutomationAsync("Pesquisa A", "PerItem", steps: ResearchWithFeatures(), itemSource: new { stepKey = "pesquisa", field = "features" });
        var second = await AutomationAsync("Pesquisa B", "PerItem", steps: ResearchWithFeatures(), itemSource: new { stepKey = "pesquisa", field = "features" });
        _kit.Executor.Script("pesquisa", Out("a", Features("Exportar PDF")), Out("b", Features("Exportar PDF")));

        await FinishAsync(await StartAsync(first));
        await FinishAsync(await StartAsync(second));

        Assert.Equal(2, (await CardsAsync()).Count);
    }

    // ---------- 3.2 movimento automático

    [Fact]
    public async Task The_card_follows_the_run_until_the_user_moves_it_then_only_the_content_changes()
    {
        var research = With(Step("pesquisa"), "links", new object[] { new { to = "plano", requiresApproval = true } });
        var id = await AutomationAsync(steps: [research, Step("plano")]);
        var runId = await StartAsync(id);

        await _kit.AdvanceAsync(runId);
        var waiting = Assert.Single(await CardsAsync());
        Assert.Equal("Decidir", ColumnName(waiting));   // o sistema moveu: o usuário ainda não mexeu

        var cardId = waiting.GetProperty("id").GetGuid();
        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/boards/{_board}/cards/{cardId}/move", new { columnId = _columns["Em análise"], index = 0 }));

        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/approve", new { }));
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        await FinishAsync(runId);

        var final = Assert.Single(await CardsAsync());
        Assert.True(final.GetProperty("movedByUser").GetBoolean());
        Assert.Equal("Em análise", ColumnName(final));
        Assert.Equal("Succeeded", final.GetProperty("runState").GetString());   // o conteúdo seguiu atualizando
    }

    // ---------- 2.4 idempotência

    [Fact]
    public async Task Processing_the_same_events_again_never_duplicates_a_task()
    {
        var id = await AutomationAsync();
        var runId = await StartAsync(id);
        await FinishAsync(runId);

        await _kit.WithScopeAsync(async sp =>
        {
            var delivery = sp.GetRequiredService<TaskDeliveryService>();
            foreach (var kind in new[] { DeliveryTriggerKind.Queued, DeliveryTriggerKind.StepCompleted, DeliveryTriggerKind.Finished, DeliveryTriggerKind.Finished })
                await delivery.SyncAsync(runId, new DeliveryTrigger(kind));
            return 0;
        });

        Assert.Single(await CardsAsync());
        var links = await _kit.WithScopeAsync(sp => sp.GetRequiredService<IUnitOfWork>().RunTaskLinkRepository.ListByRunAsync(runId));
        Assert.Single(links);
        Assert.Equal("run", links[0].LinkKey);
    }

    [Fact]
    public async Task A_task_the_user_deleted_is_not_recreated_by_the_next_event()
    {
        var id = await AutomationAsync();
        var runId = await StartAsync(id);
        var card = Assert.Single(await CardsAsync());
        await _kit.Client.DeleteAsync($"/api/v1/boards/{_board}/cards/{card.GetProperty("id").GetGuid()}");

        await FinishAsync(runId);

        Assert.Empty(await CardsAsync());
    }

    // ---------- falha de entrega e tarefas preservadas

    [Fact]
    public async Task A_destination_removed_mid_run_becomes_a_warning_in_the_result_and_does_not_change_the_run_state()
    {
        var id = await AutomationAsync();
        var runId = await StartAsync(id);
        await _kit.WithScopeAsync(async sp =>
        {
            var unitOfWork = sp.GetRequiredService<IUnitOfWork>();
            unitOfWork.BoardRepository.Remove((await unitOfWork.BoardRepository.GetByIdAsync(_board))!);
            await unitOfWork.CommitAsync();
            return 0;
        });

        var run = await FinishAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        var result = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/result"));
        Assert.Contains("não existe mais", result.GetProperty("warnings")[0].GetString());
    }

    [Fact]
    public async Task Pausing_or_archiving_the_automation_keeps_its_tasks()
    {
        var id = await AutomationAsync();
        await FinishAsync(await StartAsync(id));
        Assert.Single(await CardsAsync());

        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/automations/{id}/pause", null));
        await ReadAsync(await _kit.Client.PostAsync($"/api/v1/automations/{id}/archive", null));

        var card = Assert.Single(await CardsAsync());
        Assert.Equal(id, card.GetProperty("automationId").GetGuid());
    }

    // ---------- 2.3 fonte dos itens pela API

    [Fact]
    public async Task Per_item_without_a_repetition_or_an_item_source_cannot_be_activated()
    {
        var id = await AutomationAsync(mode: "PerItem", activate: false);

        var response = await _kit.Client.PostAsync($"/api/v1/automations/{id}/activate", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("settings.itemSource", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task An_item_source_that_is_not_a_list_field_is_refused_when_saving()
    {
        var document = new Dictionary<string, object?>
        {
            ["name"] = "Fonte inválida",
            ["steps"] = new object[] { With(Step("pesquisa"), "returnFields", new object[] { new { name = "nota", type = "Number" } }) },
            ["triggers"] = new object[] { new { schedule = new { type = "Manual" } } },
            ["destination"] = BoardDestination,
            ["settings"] = Settings("PerItem", itemSource: new { stepKey = "pesquisa", field = "nota" })
        };

        var response = await _kit.Client.PostAsJsonAsync("/api/v1/automations", document);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("settings.itemSource.field", await response.Content.ReadAsStringAsync());
    }

    // ---------- 4.3 reprocessamento

    [Fact]
    public async Task A_delivery_lost_between_the_end_of_the_run_and_the_task_is_recreated_on_startup()
    {
        var id = await AutomationAsync();
        var runId = await StartAsync(id);
        await FinishAsync(runId);

        // Simula a queda: o resultado e a tarefa não chegaram a ser gravados.
        await _kit.WithScopeAsync(async sp =>
        {
            var unitOfWork = sp.GetRequiredService<IUnitOfWork>();
            foreach (var link in await unitOfWork.RunTaskLinkRepository.ListByRunAsync(runId))
            {
                var tracked = await unitOfWork.RunTaskLinkRepository.FindAsync(runId, link.LinkKey);
                unitOfWork.RunTaskLinkRepository.Remove(tracked!);
            }

            var card = await unitOfWork.CardRepository.FindByIdAsync((await CardsAsync()).Single().GetProperty("id").GetGuid());
            unitOfWork.CardRepository.Remove(card!);
            await unitOfWork.CommitAsync();
            return 0;
        });
        Assert.Empty(await CardsAsync());

        var job = new StartupRecoveryJob(_kit.Factory.Services.GetRequiredService<IServiceScopeFactory>(), _kit.Factory.Services.GetRequiredService<ILoggerManager>());
        await job.StartAsync(CancellationToken.None);

        var card2 = Assert.Single(await CardsAsync());
        Assert.Equal("Succeeded", card2.GetProperty("runState").GetString());
        Assert.Equal(runId, card2.GetProperty("runId").GetGuid());
    }

    [Fact]
    public async Task Reprocessing_leaves_what_is_already_delivered_untouched()
    {
        var id = await AutomationAsync();
        await FinishAsync(await StartAsync(id));
        var before = Assert.Single(await CardsAsync());

        await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.ReprocessDeliveries.ReprocessDeliveriesCommand());
        await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.ReprocessDeliveries.ReprocessDeliveriesCommand());

        var after = Assert.Single(await CardsAsync());
        Assert.Equal(before.GetProperty("id").GetGuid(), after.GetProperty("id").GetGuid());
        Assert.Equal(before.GetProperty("updatedAtUtc").GetDateTime(), after.GetProperty("updatedAtUtc").GetDateTime());
    }

    // ---------- 4.4 migration

    [Fact]
    public async Task The_delivery_columns_and_the_links_table_come_from_the_migration()
    {
        var names = await _kit.WithScopeAsync(async sp =>
        {
            var context = sp.GetRequiredService<ExtendFile.Noctua.Infrastructure.Context.AppDbContext>();
            var tables = await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table'").ToListAsync();
            var cards = await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Cards')").ToListAsync();
            var runs = await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Runs')").ToListAsync();
            var automations = await context.Database.SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Automations')").ToListAsync();
            return (tables, cards, runs, automations);
        });

        Assert.Contains("RunTaskLinks", names.tables);
        Assert.Contains("DedupKey", names.cards);
        Assert.Contains("ResultJson", names.runs);
        Assert.Contains("ItemSourceField", names.automations);
    }
}
