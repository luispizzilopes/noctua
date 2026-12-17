using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Ações a partir da tarefa: abrir a execução, aprovar, rejeitar, reexecutar e disparar outra automação (RN-K06, RN-K11).</summary>
public class TaskActionsTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;
    private Guid _board;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await _kit.SetLimitsAsync();
        (_board, _) = await _kit.CreateBoardWithColumnsAsync("A fazer", "Decidir");
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private object BoardDestination => new { kind = "Board", id = _board };

    private static Dictionary<string, object?> With(Dictionary<string, object?> step, string key, object? value)
    {
        step[key] = value;
        return step;
    }

    private async Task<Guid> ApprovalAutomationAsync(string name = "Novas features")
        => await _kit.CreateAutomationAsync(name, destination: BoardDestination, steps:
        [
            With(Step("pesquisa"), "links", new object[] { new { to = "plano", requiresApproval = true } }),
            Step("plano")
        ]);

    private async Task<Guid> RunAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        return (await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)))).Value.Id;
    }

    private async Task<Guid> CardOfAsync(Guid runId)
    {
        var page = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/boards/{_board}/cards?includeArchived=true&pageSize=100"));
        return page.GetProperty("items").EnumerateArray().Single(c => c.GetProperty("runId").GetGuid() == runId).GetProperty("id").GetGuid();
    }

    private async Task<(Guid RunId, Guid CardId)> AwaitingApprovalAsync()
    {
        _kit.Executor.Script("pesquisa", StepOutcome.Succeeded(new StepOutput("Plano proposto.", """{"plano":"original"}""")));
        var runId = await RunAsync(await ApprovalAutomationAsync());
        await _kit.AdvanceAsync(runId);
        return (runId, await CardOfAsync(runId));
    }

    private Task<HttpResponseMessage> Post(string path, object? body = null) => _kit.Client.PostAsJsonAsync($"/api/v1/tasks/{path}", body ?? new { });

    // ---------- o que dá para fazer

    [Fact]
    public async Task A_task_waiting_for_approval_offers_open_approve_and_reject_but_not_rerun()
    {
        var (runId, cardId) = await AwaitingApprovalAsync();

        var actions = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/tasks/card/{cardId}/actions"));

        Assert.Equal(runId, actions.GetProperty("runId").GetGuid());
        Assert.Equal("AwaitingApproval", actions.GetProperty("runState").GetString());
        Assert.True(actions.GetProperty("canOpenRun").GetBoolean());
        Assert.True(actions.GetProperty("canApprove").GetBoolean());
        Assert.True(actions.GetProperty("canReject").GetBoolean());
        Assert.False(actions.GetProperty("canRerun").GetBoolean());
        Assert.Equal(_kit.Clock.UtcNow.AddHours(24), actions.GetProperty("approvalExpiresAtUtc").GetDateTime().ToUniversalTime());
    }

    [Fact]
    public async Task Approving_from_the_task_moves_the_run_forward()
    {
        var (runId, cardId) = await AwaitingApprovalAsync();

        var approved = await ReadAsync(await Post($"card/{cardId}/approve"));

        Assert.Equal("Queued", approved.GetProperty("state").GetString());
        Assert.Equal(runId, approved.GetProperty("id").GetGuid());
        var actions = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/tasks/card/{cardId}/actions"));
        Assert.False(actions.GetProperty("canApprove").GetBoolean());
    }

    [Fact]
    public async Task Approving_from_the_task_can_edit_the_previous_output()
    {
        var (runId, cardId) = await AwaitingApprovalAsync();

        await ReadAsync(await Post($"card/{cardId}/approve", new { editedOutput = new { summary = "Plano ajustado." } }));
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        await _kit.AdvanceAsync(runId);

        Assert.Equal("Plano ajustado.", _kit.Executor.Calls.Single(c => c.Step.Key == "plano").PreviousOutputs["pesquisa"].Summary);
    }

    [Fact]
    public async Task Rejecting_from_the_task_ends_the_run_or_asks_for_a_redo_and_needs_a_comment_for_the_redo()
    {
        var (runId, cardId) = await AwaitingApprovalAsync();

        var withoutComment = await Post($"card/{cardId}/reject", new { mode = "Redo" });
        var redo = await ReadAsync(await Post($"card/{cardId}/reject", new { mode = "Redo", comment = "faltou o orçamento" }));

        Assert.Equal(HttpStatusCode.BadRequest, withoutComment.StatusCode);
        Assert.Equal("Queued", redo.GetProperty("state").GetString());
        Assert.Equal("pesquisa", redo.GetProperty("nextStepKey").GetString());

        _kit.Executor.Script("pesquisa", StepOutcome.Succeeded(new StepOutput("Plano melhorado.")));
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        await _kit.AdvanceAsync(runId);
        var end = await ReadAsync(await Post($"card/{cardId}/reject", new { mode = "End", comment = "fora do escopo" }));

        Assert.Equal("Rejected", end.GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_finished_run_can_be_rerun_from_the_task()
    {
        var (_, cardId) = await AwaitingApprovalAsync();
        var runId = (await ReadAsync(await Post($"card/{cardId}/reject", new { mode = "End" }))).GetProperty("id").GetGuid();

        var actions = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/tasks/card/{cardId}/actions"));
        Assert.True(actions.GetProperty("canRerun").GetBoolean());
        Assert.False(actions.GetProperty("canApprove").GetBoolean());

        var rerun = await ReadAsync(await Post($"card/{cardId}/rerun"));

        Assert.NotEqual(runId, rerun.GetProperty("id").GetGuid());
        Assert.Equal(runId, rerun.GetProperty("rerunOfId").GetGuid());
    }

    [Fact]
    public async Task Rerunning_a_run_that_is_still_going_is_a_conflict()
    {
        var (_, cardId) = await AwaitingApprovalAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await Post($"card/{cardId}/rerun")).StatusCode);
    }

    [Fact]
    public async Task A_todo_item_works_the_same_way()
    {
        var list = await _kit.CreateTodoListAsync();
        _kit.Executor.Script("pesquisa", StepOutcome.Succeeded(new StepOutput("Plano proposto.")));
        var id = await _kit.CreateAutomationAsync("Com lista", destination: new { kind = "TodoList", id = list }, steps:
        [
            With(Step("pesquisa"), "links", new object[] { new { to = "plano", requiresApproval = true } }), Step("plano")
        ]);
        var runId = await RunAsync(id);
        await _kit.AdvanceAsync(runId);
        var items = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/todo-lists/{list}/items?includeCompleted=true"));
        var itemId = items.GetProperty("items").EnumerateArray().Single().GetProperty("id").GetGuid();

        var actions = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/tasks/todo-item/{itemId}/actions"));
        var approved = await ReadAsync(await Post($"todo-item/{itemId}/approve"));

        Assert.True(actions.GetProperty("canApprove").GetBoolean());
        Assert.Equal("Queued", approved.GetProperty("state").GetString());
    }

    // ---------- tarefa que não veio de execução e erros

    private async Task<Guid> ManualCardAsync(string title = "Ideia solta", string? summary = "Anotei ontem.")
    {
        var response = await _kit.Client.PostAsJsonAsync($"/api/v1/boards/{_board}/cards", new
        {
            columnId = (await ReadAsync(await _kit.Client.GetAsync($"/api/v1/boards/{_board}"))).GetProperty("columns")[0].GetProperty("id").GetGuid(),
            title, summary,
            artifacts = new[] { new { kind = "Link", label = "doc", target = "https://exemplo.com/doc" } }
        });
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task A_manual_task_has_no_run_to_open_approve_or_repeat()
    {
        var cardId = await ManualCardAsync();

        var actions = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/tasks/card/{cardId}/actions"));

        Assert.Equal(JsonValueKind.Null, actions.GetProperty("runId").ValueKind);
        Assert.False(actions.GetProperty("canOpenRun").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Post($"card/{cardId}/approve")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post($"card/{cardId}/rerun")).StatusCode);
    }

    [Fact]
    public async Task An_unknown_task_is_404_and_an_unknown_kind_is_400()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _kit.Client.GetAsync($"/api/v1/tasks/card/{Guid.NewGuid()}/actions")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post($"todo-item/{Guid.NewGuid()}/approve")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _kit.Client.GetAsync($"/api/v1/tasks/note/{Guid.NewGuid()}/actions")).StatusCode);
    }

    // ---------- disparar outra automação (RN-K11)

    private async Task<Guid> ImplementAsync(string name = "Implementar feature", bool activate = true)
        => await _kit.CreateAutomationAsync(name, activate: activate, steps:
        [
            Step("implementar", "Implemente: {tarefa.titulo}\n{tarefa.resumo}\nLinks:\n{tarefa.links}", "Free")
        ]);

    [Fact]
    public async Task Triggering_another_automation_from_a_task_passes_the_task_as_input_and_links_the_new_run_to_it()
    {
        var (_, cardId) = await AwaitingApprovalAsync();
        var implement = await ImplementAsync();

        var started = await ReadAsync(await Post($"card/{cardId}/trigger-automation", new { automationId = implement }));

        var newRunId = started.GetProperty("id").GetGuid();
        Assert.Equal("Manual", started.GetProperty("trigger").GetString());
        Assert.Equal(implement, started.GetProperty("automationId").GetGuid());
        var variables = started.GetProperty("variables");
        Assert.Contains("Novas features", variables.GetProperty("tarefa.titulo").GetString());
        Assert.Contains("Plano proposto.", variables.GetProperty("tarefa.resumo").GetString());

        var actions = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/tasks/card/{cardId}/actions"));
        Assert.Contains(actions.GetProperty("relatedRuns").EnumerateArray(),
            r => r.GetProperty("runId").GetGuid() == newRunId && r.GetProperty("relation").GetString() == "triggered");

        await _kit.AdvanceAsync(newRunId);
        Assert.Contains("Plano proposto.", _kit.Executor.Calls.Last(c => c.Step.Key == "implementar").Variables["tarefa.resumo"]);
    }

    [Fact]
    public async Task The_task_data_reaches_the_instruction_of_the_triggered_automation()
    {
        using var kit = await CreatePipelineAsync(new PipelineOptions { Claude = new FakeClaudeOptions { Fixtures = ["etapa-plano.jsonl"] } });
        if (kit.Claude is null) return;
        var (board, _) = await kit.CreateBoardWithColumnsAsync("A fazer");
        var cardResponse = await kit.Client.PostAsJsonAsync($"/api/v1/boards/{board}/cards", new
        {
            columnId = (await ReadAsync(await kit.Client.GetAsync($"/api/v1/boards/{board}"))).GetProperty("columns")[0].GetProperty("id").GetGuid(),
            title = "Exportar relatório em PDF", summary = "Pedido por três usuários.",
            artifacts = new[] { new { kind = "Link", label = "doc", target = "https://exemplo.com/pedido" } }
        });
        var cardId = (await ReadAsync(cardResponse)).GetProperty("id").GetGuid();
        var implement = await kit.CreateAutomationAsync("Implementar feature", steps:
        [
            With(Step("implementar", "Implemente: {tarefa.titulo}\n{tarefa.resumo}\nLinks:\n{tarefa.links}", "Planning"), "returnFields", new object[] { new { name = "plano", type = "Text" } })
        ]);

        var started = await ReadAsync(await kit.Client.PostAsJsonAsync($"/api/v1/tasks/card/{cardId}/trigger-automation", new { automationId = implement }));
        await kit.AdvanceAsync(started.GetProperty("id").GetGuid());

        var sent = kit.Claude.StandardInput;
        Assert.Contains("Implemente: Exportar relatório em PDF", sent);
        Assert.Contains("Pedido por três usuários.", sent);
        Assert.Contains("https://exemplo.com/pedido", sent);
    }

    [Fact]
    public async Task Triggering_a_paused_or_missing_automation_or_with_an_unknown_variable_is_refused()
    {
        var (_, cardId) = await AwaitingApprovalAsync();
        var draft = await ImplementAsync("Rascunho", activate: false);
        var implement = await ImplementAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await Post($"card/{cardId}/trigger-automation", new { automationId = draft })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post($"card/{cardId}/trigger-automation", new { automationId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await Post($"card/{cardId}/trigger-automation", new { automationId = implement, variables = new Dictionary<string, string> { ["nada"] = "x" } })).StatusCode);
    }

    [Fact]
    public async Task A_manual_task_can_trigger_an_automation_too()
    {
        var cardId = await ManualCardAsync("Ideia solta", "Anotei ontem.");
        var implement = await ImplementAsync();

        var started = await ReadAsync(await Post($"card/{cardId}/trigger-automation", new { automationId = implement }));

        var variables = started.GetProperty("variables");
        Assert.Equal("Anotei ontem.", variables.GetProperty("tarefa.resumo").GetString());
        Assert.Equal("https://exemplo.com/doc", variables.GetProperty("tarefa.links").GetString());
        Assert.Contains("Ideia solta", variables.GetProperty("tarefa.conteudo").GetString());
    }

    [Fact]
    public async Task The_automations_own_variables_can_be_passed_along_with_the_task()
    {
        var cardId = await ManualCardAsync();
        var implement = await _kit.CreateAutomationAsync("Com variável", variables: [new { name = "tom", defaultValue = "formal" }],
            steps: [Step("implementar", "Escreva em tom {tom} sobre {tarefa.titulo}")]);

        var started = await ReadAsync(await Post($"card/{cardId}/trigger-automation",
            new { automationId = implement, variables = new Dictionary<string, string> { ["tom"] = "casual" } }));

        Assert.Equal("casual", started.GetProperty("variables").GetProperty("tom").GetString());
        Assert.Equal("Ideia solta", started.GetProperty("variables").GetProperty("tarefa.titulo").GetString());
    }

    [Fact]
    public void The_routes_are_documented_in_the_swagger_document()
    {
        var document = _kit.Factory.Services.GetService(typeof(Swashbuckle.AspNetCore.Swagger.ISwaggerProvider)) as Swashbuckle.AspNetCore.Swagger.ISwaggerProvider;

        var paths = document!.GetSwagger("v1").Paths;

        foreach (var route in new[] { "actions", "approve", "reject", "rerun", "trigger-automation" })
            Assert.Contains(paths.Keys, p => p == $"/api/v1/tasks/{{kind}}/{{id}}/{route}");
        Assert.Contains("/api/v1/runs/{id}/result", paths.Keys);
    }
}
