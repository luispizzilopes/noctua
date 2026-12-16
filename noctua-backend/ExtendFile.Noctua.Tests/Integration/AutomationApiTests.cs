using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DomainBoardCard = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;

namespace ExtendFile.Noctua.Tests.Integration;

public class AutomationApiTests : IDisposable
{
    private const string Url = "/api/v1/automations";

    private readonly TempDirectory _temp = new();
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        _temp.Dispose();
    }

    /// <summary>Fábrica com o CLI falso: o Claude Code "está instalado e pronto", como a ativação exige.</summary>
    private NoctuaWebApplicationFactory NewFactory(Action<IServiceCollection>? configure = null, bool claude = true)
    {
        FakeClaude? fake = claude && FakeClaude.IsSupported ? FakeClaude.Create(_temp) : null;
        var factory = new NoctuaWebApplicationFactory
        {
            ConfigureServices = services =>
            {
                if (fake is not null)
                    services.AddSingleton(ClaudeTestKit.Settings(fake.ScriptPath));
                configure?.Invoke(services);
            }
        };
        _disposables.Add(factory);
        return factory;
    }

    // ---------- montagem dos documentos

    private static Dictionary<string, object?> Step(
        string key, string? name = null, string instruction = "Faça algo.", string type = "Free",
        object[]? links = null, Guid? workspaceId = null, object? returnFields = null, object? permissions = null)
        => new()
        {
            ["key"] = key, ["name"] = name ?? key.ToUpperInvariant(), ["instruction"] = instruction, ["actionType"] = type,
            ["links"] = links, ["workspaceId"] = workspaceId, ["returnFields"] = returnFields, ["permissions"] = permissions
        };

    private static object Link(string to, object? condition = null) => new { to, condition };

    private static object ManualTrigger => new { schedule = new { type = "Manual" } };

    private static Dictionary<string, object?> Doc(
        string name = "Novas features", Guid? boardId = null, object[]? steps = null, object[]? triggers = null, object? settings = null)
        => new()
        {
            ["name"] = name,
            ["steps"] = steps ?? [Step("pesquisa")],
            ["triggers"] = triggers ?? [ManualTrigger],
            ["destination"] = boardId is null ? null : new { kind = "Board", id = boardId },
            ["settings"] = settings
        };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.Clone();
    }

    private static async Task<IReadOnlyDictionary<string, string>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("errors").EnumerateObject().ToDictionary(p => p.Name, p => string.Join(" | ", p.Value.EnumerateArray().Select(v => v.GetString())));
    }

    private static string[] Problems(JsonElement automation)
        => automation.GetProperty("activationProblems").EnumerateArray().Select(p => p.GetProperty("field").GetString()!).ToArray();

    private static Guid IdOf(JsonElement automation) => automation.GetProperty("id").GetGuid();

    private async Task<(Guid BoardId, Guid ColumnId)> CreateBoardAsync(HttpClient client, string name = "Kerdos")
    {
        var board = await ReadAsync(await client.PostAsJsonAsync("/api/v1/boards", new { name }));
        return (board.GetProperty("id").GetGuid(), board.GetProperty("columns")[0].GetProperty("id").GetGuid());
    }

    private async Task<Guid> CreateWorkspaceAsync(HttpClient client, string name = "Planilhas")
    {
        var folder = _temp.Combine("ws-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(folder);
        var workspace = await ReadAsync(await client.PostAsJsonAsync("/api/v1/workspaces", new { name, path = folder }));
        return workspace.GetProperty("id").GetGuid();
    }

    private async Task<JsonElement> CreateOkAsync(HttpClient client, object document)
        => await ReadAsync(await client.PostAsJsonAsync(Url, document));

    /// <summary>Automação completa e ativável, com o quadro de destino.</summary>
    private async Task<JsonElement> CreateReadyAsync(HttpClient client, string name = "Novas features")
    {
        var (boardId, _) = await CreateBoardAsync(client, "Quadro " + name);
        return await CreateOkAsync(client, Doc(name, boardId));
    }

    private async Task<JsonElement> ActivateAsync(HttpClient client, Guid id)
        => await ReadAsync(await client.PostAsync($"{Url}/{id}/activate", null));

    // ---------- 4.1 cadastro

    [Fact]
    public async Task Incomplete_draft_is_saved_and_the_response_lists_what_is_missing()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var created = await CreateOkAsync(client, new { name = "  Rascunho  " });

        Assert.Equal("Draft", created.GetProperty("status").GetString());
        Assert.Equal("Rascunho", created.GetProperty("definition").GetProperty("name").GetString());
        Assert.Equal(0, created.GetProperty("currentVersion").GetInt32());
        var problems = Problems(created);
        Assert.Contains("steps", problems);
        Assert.Contains("triggers", problems);
        Assert.Contains("destination", problems);
    }

    [Fact]
    public async Task Defaults_are_returned_resolved_in_the_definition()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var created = await CreateOkAsync(client, Doc(steps: [Step("codigo", type: "Code")]));

        var settings = created.GetProperty("definition").GetProperty("settings");
        Assert.Equal("PerRun", settings.GetProperty("taskCreationMode").GetString());
        Assert.Equal("RunOnce", settings.GetProperty("missedRunPolicy").GetString());
        Assert.Equal("Skip", settings.GetProperty("overlapPolicy").GetString());
        Assert.Equal("Normal", settings.GetProperty("priority").GetString());
        Assert.False(settings.GetProperty("createTaskWhenNoAction").GetBoolean());
        var step = created.GetProperty("definition").GetProperty("steps")[0];
        Assert.Equal(90, step.GetProperty("maxDurationMinutes").GetInt32());
        Assert.True(step.GetProperty("permissions").GetProperty("pushCode").GetBoolean());
        Assert.NotEqual(Guid.Empty, step.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Several_problems_come_back_at_once_each_with_its_field_path()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Doc("", steps:
        [
            Step("Ruim", "", links: [Link("fantasma")]),
            Step("b", "B", returnFields: new[] { new { name = "x", type = "Number", min = 5, max = 1 } })
        ], triggers: [new { schedule = new { type = "Interval", everyMinutes = 1 } }]));

        var errors = await ErrorsAsync(response);
        Assert.Contains("name", errors.Keys);
        Assert.Contains("steps[0].key", errors.Keys);
        Assert.Contains("steps[0].name", errors.Keys);
        Assert.Contains("steps[1].returnFields[0].min", errors.Keys);
        Assert.Contains("triggers[0].schedule.everyMinutes", errors.Keys);
        Assert.True(errors.Count >= 5);
    }

    [Fact]
    public async Task Graph_errors_cite_the_path_and_the_steps_of_the_cycle()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var loop = await ErrorsAsync(await client.PostAsJsonAsync(Url, Doc(steps:
            [Step("pesquisa", "Pesquisa", links: [Link("plano")]), Step("plano", "Plano", links: [Link("pesquisa")])])));
        var condition = await ErrorsAsync(await client.PostAsJsonAsync(Url, Doc(steps:
            [Step("a", links: [Link("b", new { kind = "Field", field = "relevancia", @operator = "GreaterThanOrEqual", value = "7" })]), Step("b")])));
        var join = await CreateOkAsync(client, Doc("Junção", steps:
        [
            Step("pesquisa", links: [Link("plano"), Link("ideia")]),
            Step("plano", links: [Link("resumo")]), Step("ideia", links: [Link("resumo")]), Step("resumo")
        ]));

        Assert.Contains("Pesquisa → Plano → Pesquisa", loop.Values.Single(v => v.Contains("laço")));
        Assert.Contains("steps[0].links[0].condition", condition.Keys);
        Assert.Equal(4, join.GetProperty("definition").GetProperty("steps").GetArrayLength());
    }

    [Fact]
    public async Task Both_timing_kinds_on_a_link_and_a_misplaced_otherwise_are_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var timing = await ErrorsAsync(await client.PostAsJsonAsync(Url, Doc(steps:
            [Step("a", links: [new { to = "b", timing = new { delayMinutes = 30, startAt = "02:00" } }]), Step("b")])));
        var otherwise = await ErrorsAsync(await client.PostAsJsonAsync(Url, Doc(steps:
            [Step("a", links: [Link("b", new { kind = "Otherwise" }), Link("c", new { kind = "Status", status = "Success" })]), Step("b"), Step("c")])));

        Assert.Contains("steps[0].links[0].timing", timing.Keys);
        Assert.Contains("steps[0].links[0].condition", otherwise.Keys);
    }

    [Fact]
    public async Task Duplicate_name_ignoring_case_and_edge_spaces_is_409_on_create_and_update()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateOkAsync(client, Doc("Pesquisa"));
        var other = await CreateOkAsync(client, Doc("Outra"));

        var create = await client.PostAsJsonAsync(Url, Doc("  PESQUISA "));
        var update = await client.PutAsJsonAsync($"{Url}/{IdOf(other)}", Doc("pesquisa"));
        var sameName = await client.PutAsJsonAsync($"{Url}/{IdOf(other)}", Doc("OUTRA"));

        await create.AssertProblemAsync(HttpStatusCode.Conflict, "Automation.NameInUse");
        await update.AssertProblemAsync(HttpStatusCode.Conflict, "Automation.NameInUse");
        Assert.Equal(HttpStatusCode.OK, sameName.StatusCode);
    }

    [Fact]
    public async Task Update_replaces_the_whole_definition_keeping_the_identity_of_surviving_steps()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var created = await CreateOkAsync(client, Doc(steps: [Step("a", links: [Link("b")]), Step("b")]));
        var steps = created.GetProperty("definition").GetProperty("steps");
        var aId = steps[0].GetProperty("id").GetGuid();

        var kept = new Dictionary<string, object?>
        {
            ["id"] = aId, ["key"] = "a", ["name"] = "A", ["instruction"] = "Nova", ["actionType"] = "Free", ["links"] = new[] { Link("c") }
        };
        var edited = Doc("Renomeada", steps: [kept, Step("c")], triggers: []);
        var updated = await ReadAsync(await client.PutAsJsonAsync($"{Url}/{IdOf(created)}", edited));

        var definition = updated.GetProperty("definition");
        Assert.Equal("Renomeada", definition.GetProperty("name").GetString());
        Assert.Equal(["a", "c"], definition.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("key").GetString()!).ToArray());
        Assert.Equal(aId, definition.GetProperty("steps")[0].GetProperty("id").GetGuid());
        Assert.Equal("Nova", definition.GetProperty("steps")[0].GetProperty("instruction").GetString());
    }

    [Fact]
    public async Task Update_of_unknown_or_archived_automation_is_404_or_409()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var created = await CreateOkAsync(client, Doc());
        await client.PostAsync($"{Url}/{IdOf(created)}/archive", null);

        await (await client.PutAsJsonAsync($"{Url}/{Guid.NewGuid()}", Doc())).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
        await (await client.PutAsJsonAsync($"{Url}/{IdOf(created)}", Doc("Outro")))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Automation.Archived");
    }

    [Fact]
    public async Task Failed_update_changes_nothing_stored()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var created = await CreateOkAsync(client, Doc("Estável"));

        var bad = await client.PutAsJsonAsync($"{Url}/{IdOf(created)}", Doc("Mudou", triggers: [new { schedule = new { type = "Cron", cronExpression = "99 * * * *" } }]));

        await ErrorsAsync(bad);
        var stored = await ReadAsync(await client.GetAsync($"{Url}/{IdOf(created)}"));
        Assert.Equal("Estável", stored.GetProperty("definition").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData(nameof(ExtendFile.Noctua.Presentation.Controllers.V1.AutomationController.Create))]
    [InlineData(nameof(ExtendFile.Noctua.Presentation.Controllers.V1.AutomationController.Update))]
    public void Definition_endpoints_carry_the_request_size_limit(string action)
    {
        // O TestServer não aplica o limite (só o Kestrel). O valor de 1 MB e o 413 foram conferidos contra o servidor real;
        // aqui fica a garantia de que as duas ações continuam marcadas e o 413 (ErrorMiddleware) é coberto em ApiPipelineTests.
        var method = typeof(ExtendFile.Noctua.Presentation.Controllers.V1.AutomationController).GetMethod(action)!;

        Assert.Single(method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute), inherit: false));
    }

    [Fact]
    public async Task Unrestricted_mode_needs_the_double_confirmation_and_shows_the_alert_flag()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var unconfirmed = Step("a", "Aplicar tudo");
        unconfirmed["unrestricted"] = true;
        unconfirmed["unrestrictedConfirmation"] = new { confirmed = true, stepName = "" };
        var confirmed = Step("a", "Aplicar tudo");
        confirmed["unrestricted"] = true;
        confirmed["unrestrictedConfirmation"] = new { confirmed = true, stepName = "Aplicar tudo" };

        var refused = await ErrorsAsync(await client.PostAsJsonAsync(Url, Doc("Sem", steps: [unconfirmed])));
        var created = await CreateOkAsync(client, Doc("Com", steps: [confirmed]));

        Assert.Contains("steps[0].unrestrictedConfirmation", refused.Keys);
        Assert.True(created.GetProperty("hasUnrestrictedStep").GetBoolean());
        Assert.DoesNotContain((await ReadAsync(await client.GetAsync(Url))).GetProperty("items").EnumerateArray(), i => i.GetProperty("name").GetString() == "Sem");
    }

    // ---------- 4.2 estados

    [Fact]
    public async Task Activation_with_everything_in_order_makes_it_active_and_registers_version_1()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var created = await CreateReadyAsync(client);

        var activated = await ActivateAsync(client, IdOf(created));

        Assert.Equal("Active", activated.GetProperty("status").GetString());
        Assert.Equal(1, activated.GetProperty("currentVersion").GetInt32());
        Assert.True(activated.GetProperty("everActivated").GetBoolean());
        var versions = await ReadAsync(await client.GetAsync($"{Url}/{IdOf(created)}/versions"));
        Assert.Equal(1, versions.GetArrayLength());
        Assert.True(versions[0].GetProperty("isCurrent").GetBoolean());
    }

    [Fact]
    public async Task Activation_refused_lists_every_reason_and_leaves_the_automation_a_draft()
    {
        using var factory = NewFactory(claude: false);
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, _) = await CreateBoardAsync(client);
        var created = await CreateOkAsync(client, Doc(boardId: boardId, steps: [Step("a", instruction: " ", workspaceId: Guid.NewGuid())], triggers: []));

        var response = await client.PostAsync($"{Url}/{IdOf(created)}/activate", null);

        var errors = await ErrorsAsync(response);
        Assert.Contains("claude", errors.Keys);
        Assert.Contains("triggers", errors.Keys);
        Assert.Contains("steps[0].instruction", errors.Keys);
        Assert.Contains("steps[0].workspaceId", errors.Keys);
        Assert.Contains("espaço de trabalho indisponível", errors["steps[0].workspaceId"]);
        var stored = await ReadAsync(await client.GetAsync($"{Url}/{IdOf(created)}"));
        Assert.Equal("Draft", stored.GetProperty("status").GetString());
        Assert.Equal(0, stored.GetProperty("currentVersion").GetInt32());
    }

    [Fact]
    public async Task Undefined_variable_is_saved_in_a_draft_but_refused_on_activation_citing_it()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, _) = await CreateBoardAsync(client);
        var created = await CreateOkAsync(client, Doc(boardId: boardId, steps: [Step("a", instruction: "Pesquise {produto}.")]));

        var errors = await ErrorsAsync(await client.PostAsync($"{Url}/{IdOf(created)}/activate", null));

        Assert.Contains("{produto}", errors["steps[0].instruction"]);
    }

    [Fact]
    public async Task Pause_resume_archive_and_unarchive_follow_the_state_machine()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = IdOf(await CreateReadyAsync(client));
        await ActivateAsync(client, id);

        var paused = await ReadAsync(await client.PostAsync($"{Url}/{id}/pause", null));
        var resumed = await ReadAsync(await client.PostAsync($"{Url}/{id}/resume", null));
        var archived = await ReadAsync(await client.PostAsync($"{Url}/{id}/archive", null));
        var restored = await ReadAsync(await client.PostAsync($"{Url}/{id}/unarchive", null));

        Assert.Equal("Paused", paused.GetProperty("status").GetString());
        Assert.Equal("Active", resumed.GetProperty("status").GetString());
        Assert.Equal("Archived", archived.GetProperty("status").GetString());
        Assert.Equal("Draft", restored.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Invalid_transitions_are_409_and_unknown_ids_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var draft = IdOf(await CreateReadyAsync(client, "Rascunho"));
        var active = IdOf(await CreateReadyAsync(client, "Ativa"));
        await ActivateAsync(client, active);

        foreach (var path in new[] { $"{draft}/pause", $"{draft}/resume", $"{draft}/unarchive", $"{active}/activate", $"{active}/unarchive" })
            await (await client.PostAsync($"{Url}/{path}", null)).AssertProblemAsync(HttpStatusCode.Conflict, "Automation.InvalidTransition");

        foreach (var action in new[] { "activate", "pause", "resume", "archive", "unarchive", "duplicate" })
            await (await client.PostAsync($"{Url}/{Guid.NewGuid()}/{action}", null)).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
    }

    // ---------- 4.3 duplicar e modelos

    [Fact]
    public async Task Duplicate_is_a_draft_named_copy_without_history_and_with_new_identities()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var original = await CreateReadyAsync(client, "Pesquisa");
        await ActivateAsync(client, IdOf(original));

        var first = await ReadAsync(await client.PostAsync($"{Url}/{IdOf(original)}/duplicate", null));
        var second = await ReadAsync(await client.PostAsync($"{Url}/{IdOf(original)}/duplicate", null));

        Assert.Equal("Pesquisa (cópia)", first.GetProperty("definition").GetProperty("name").GetString());
        Assert.Equal("Pesquisa (cópia 2)", second.GetProperty("definition").GetProperty("name").GetString());
        Assert.Equal("Draft", first.GetProperty("status").GetString());
        Assert.Equal(0, first.GetProperty("currentVersion").GetInt32());
        Assert.False(first.GetProperty("everActivated").GetBoolean());
        var originalStep = (await ReadAsync(await client.GetAsync($"{Url}/{IdOf(original)}"))).GetProperty("definition").GetProperty("steps")[0];
        Assert.NotEqual(originalStep.GetProperty("id").GetGuid(), first.GetProperty("definition").GetProperty("steps")[0].GetProperty("id").GetGuid());
        Assert.Empty((await ReadAsync(await client.GetAsync($"{Url}/{IdOf(first)}/versions"))).EnumerateArray());
    }

    [Fact]
    public async Task Duplicating_drops_the_unrestricted_mode_so_it_must_be_confirmed_again()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var step = Step("a", "Aplicar tudo");
        step["unrestricted"] = true;
        step["unrestrictedConfirmation"] = new { confirmed = true, stepName = "Aplicar tudo" };
        var original = await CreateOkAsync(client, Doc(steps: [step]));

        var copy = await ReadAsync(await client.PostAsync($"{Url}/{IdOf(original)}/duplicate", null));

        Assert.True(original.GetProperty("hasUnrestrictedStep").GetBoolean());
        Assert.False(copy.GetProperty("hasUnrestrictedStep").GetBoolean());
    }

    [Fact]
    public async Task The_three_templates_are_listed_with_their_names()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var templates = await ReadAsync(await client.GetAsync($"{Url}/templates"));

        Assert.Equal(["Pesquisa diária", "Pesquisa → Plano → PR", "Atualizar planilha"],
            templates.EnumerateArray().Select(t => t.GetProperty("name").GetString()!).ToArray());
        Assert.Equal([1, 3, 2], templates.EnumerateArray().Select(t => t.GetProperty("stepCount").GetInt32()).ToArray());
    }

    [Theory]
    [InlineData("pesquisa-diaria", new[] { "destination" })]
    [InlineData("pesquisa-plano-pr", new[] { "destination", "steps[2].workspaceId" })]
    [InlineData("atualizar-planilha", new[] { "destination" })]
    public async Task Each_template_makes_a_valid_draft_whose_only_problems_are_the_pending_workspace_and_destination(string key, string[] pending)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var created = await ReadAsync(await client.PostAsJsonAsync($"{Url}/from-template", new { templateKey = key }));

        Assert.Equal("Draft", created.GetProperty("status").GetString());
        Assert.Equal(pending.Order(), Problems(created).Order());
    }

    [Fact]
    public async Task Template_with_a_destination_and_workspace_filled_in_can_be_activated()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var created = await ReadAsync(await client.PostAsJsonAsync($"{Url}/from-template", new { templateKey = "atualizar-planilha", name = "Cotações" }));
        var (boardId, _) = await CreateBoardAsync(client);
        var definition = JsonSerializer.Deserialize<Dictionary<string, object?>>(created.GetProperty("definition").GetRawText())!;
        definition["destination"] = new { kind = "Board", id = boardId };

        var updated = await ReadAsync(await client.PutAsJsonAsync($"{Url}/{IdOf(created)}", definition));
        var activated = await ActivateAsync(client, IdOf(updated));

        Assert.Empty(Problems(updated));
        Assert.Equal("Active", activated.GetProperty("status").GetString());
        Assert.Equal("Cotações", activated.GetProperty("definition").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Template_name_can_be_overridden_conflicts_are_409_and_unknown_templates_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await client.PostAsJsonAsync($"{Url}/from-template", new { templateKey = "pesquisa-diaria" });

        var again = await client.PostAsJsonAsync($"{Url}/from-template", new { templateKey = "pesquisa-diaria" });
        var renamed = await client.PostAsJsonAsync($"{Url}/from-template", new { templateKey = "pesquisa-diaria", name = "Minha pesquisa" });
        var unknown = await client.PostAsJsonAsync($"{Url}/from-template", new { templateKey = "nada" });
        var blank = await client.PostAsJsonAsync($"{Url}/from-template", new { templateKey = "" });

        await again.AssertProblemAsync(HttpStatusCode.Conflict, "Automation.NameInUse");
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "Automation.Template.NotFound");
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
    }

    // ---------- 4.4 versões

    [Fact]
    public async Task Editing_a_never_activated_draft_creates_no_version_but_editing_an_active_one_does()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, _) = await CreateBoardAsync(client);
        var created = await CreateOkAsync(client, Doc(boardId: boardId));
        var id = IdOf(created);

        await client.PutAsJsonAsync($"{Url}/{id}", Doc("Rascunho editado", boardId));
        Assert.Empty((await ReadAsync(await client.GetAsync($"{Url}/{id}/versions"))).EnumerateArray());

        await ActivateAsync(client, id);                                         // versão 1
        var edited = await ReadAsync(await client.PutAsJsonAsync($"{Url}/{id}", Doc("Rascunho editado", boardId, [Step("pesquisa", instruction: "Nova instrução.")])));
        var unchanged = await ReadAsync(await client.PutAsJsonAsync($"{Url}/{id}", JsonSerializer.Deserialize<Dictionary<string, object?>>(edited.GetProperty("definition").GetRawText())!));

        Assert.Equal("Active", edited.GetProperty("status").GetString());
        Assert.Equal(2, edited.GetProperty("currentVersion").GetInt32());
        Assert.Equal(2, unchanged.GetProperty("currentVersion").GetInt32());     // salvar sem mudar nada não gera versão
        var versions = await ReadAsync(await client.GetAsync($"{Url}/{id}/versions"));
        Assert.Equal([2, 1], versions.EnumerateArray().Select(v => v.GetProperty("number").GetInt32()).ToArray());
    }

    [Fact]
    public async Task Diff_shows_what_changed_between_two_versions()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, _) = await CreateBoardAsync(client);
        var created = await CreateOkAsync(client, Doc(boardId: boardId, steps: [Step("a", instruction: "Antes.", links: [Link("b")]), Step("b")]));
        var id = IdOf(created);
        await ActivateAsync(client, id);
        var current = JsonSerializer.Deserialize<Dictionary<string, object?>>((await ReadAsync(await client.GetAsync($"{Url}/{id}"))).GetProperty("definition").GetRawText())!;
        var steps = JsonSerializer.Deserialize<List<Dictionary<string, object?>>>(JsonSerializer.Serialize(current["steps"]))!;
        steps[0]["instruction"] = "Depois.";          // etapa alterada
        steps[0]["links"] = new[] { Link("c") };      // a ligação para "b" sai e a de "c" entra
        steps.RemoveAt(1);                            // "b" removida
        steps.Add(Step("c"));                         // "c" adicionada
        current["steps"] = steps;
        await ReadAsync(await client.PutAsJsonAsync($"{Url}/{id}", current));

        var diff = await ReadAsync(await client.GetAsync($"{Url}/{id}/versions/diff?from=1&to=2"));

        var entries = diff.EnumerateArray().ToArray();
        Assert.Contains(entries, e => e.GetProperty("scope").GetString() == "Step" && e.GetProperty("kind").GetString() == "Changed"
                                       && e.GetProperty("fields").EnumerateArray().Any(f => f.GetProperty("field").GetString() == "instruction"));
        Assert.Contains(entries, e => e.GetProperty("scope").GetString() == "Step" && e.GetProperty("kind").GetString() == "Added" && e.GetProperty("subject").GetString() == "C");
        Assert.Contains(entries, e => e.GetProperty("scope").GetString() == "Step" && e.GetProperty("kind").GetString() == "Removed" && e.GetProperty("subject").GetString() == "B");
        Assert.Contains(entries, e => e.GetProperty("scope").GetString() == "Link");
        Assert.Empty((await ReadAsync(await client.GetAsync($"{Url}/{id}/versions/diff?from=2&to=2"))).EnumerateArray());
        await (await client.GetAsync($"{Url}/{id}/versions/diff?from=1&to=9")).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.Version.NotFound");
    }

    [Fact]
    public async Task Restoring_version_2_while_on_version_5_creates_version_6_identical_to_version_2()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, _) = await CreateBoardAsync(client);
        var id = IdOf(await CreateOkAsync(client, Doc(boardId: boardId)));
        await ActivateAsync(client, id);                                                                                       // v1
        foreach (var text in new[] { "Segunda.", "Terceira.", "Quarta.", "Quinta." })                                         // v2..v5
            await ReadAsync(await client.PutAsJsonAsync($"{Url}/{id}", Doc("Novas features", boardId, [Step("pesquisa", instruction: text)])));
        var db = factory.Services.CreateScope();
        var versionTwo = await db.ServiceProvider.GetRequiredService<IUnitOfWork>().AutomationRepository.GetVersionAsync(id, 2);
        db.Dispose();
        Assert.Equal(5, (await ReadAsync(await client.GetAsync($"{Url}/{id}"))).GetProperty("currentVersion").GetInt32());

        var restored = await ReadAsync(await client.PostAsync($"{Url}/{id}/versions/2/restore", null));

        Assert.Equal(6, restored.GetProperty("currentVersion").GetInt32());
        Assert.Equal("Segunda.", restored.GetProperty("definition").GetProperty("steps")[0].GetProperty("instruction").GetString());
        var scope = factory.Services.CreateScope();
        var versionSix = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().AutomationRepository.GetVersionAsync(id, 6);
        scope.Dispose();
        Assert.Equal(versionTwo!.SnapshotJson, versionSix!.SnapshotJson);
        Assert.Empty((await ReadAsync(await client.GetAsync($"{Url}/{id}/versions/diff?from=2&to=6"))).EnumerateArray());
    }

    [Fact]
    public async Task Restoring_an_unknown_version_is_404_and_restoring_into_an_archived_automation_is_409()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = IdOf(await CreateReadyAsync(client));
        await ActivateAsync(client, id);

        await (await client.PostAsync($"{Url}/{id}/versions/9/restore", null)).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.Version.NotFound");
        await client.PostAsync($"{Url}/{id}/archive", null);
        await (await client.PostAsync($"{Url}/{id}/versions/1/restore", null)).AssertProblemAsync(HttpStatusCode.Conflict, "Automation.Archived");
    }

    // ---------- 4.5 exclusão

    private static HttpRequestMessage DeleteRequest(Guid id, object body)
        => new(HttpMethod.Delete, $"{Url}/{id}") { Content = JsonContent.Create(body) };

    [Fact]
    public async Task Delete_without_confirmation_or_without_the_history_choice_is_400_and_keeps_the_automation()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = IdOf(await CreateOkAsync(client, Doc()));

        var noConfirm = await client.SendAsync(DeleteRequest(id, new { keepHistory = true }));
        var noChoice = await client.SendAsync(DeleteRequest(id, new { confirm = true }));

        var errors = await ErrorsAsync(noConfirm);
        Assert.Contains(errors.Keys, k => k.EndsWith("confirm"));
        Assert.Contains((await ErrorsAsync(noChoice)).Keys, k => k.EndsWith("keepHistory"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Url}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_keeping_the_history_hides_the_automation_frees_the_name_and_keeps_its_tasks()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, columnId) = await CreateBoardAsync(client);
        var id = IdOf(await CreateOkAsync(client, Doc("Pesquisa", boardId)));
        var cardId = await SeedLinkedTasksAsync(factory, id, boardId, columnId);

        var deleted = await client.SendAsync(DeleteRequest(id, new { confirm = true, keepHistory = true }));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await (await client.GetAsync($"{Url}/{id}")).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
        Assert.DoesNotContain((await ReadAsync(await client.GetAsync(Url))).GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/boards/{boardId}/cards/{cardId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(Url, Doc("Pesquisa"))).StatusCode);    // o nome ficou livre
        await using var scope = factory.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<ExtendFile.Noctua.Infrastructure.Context.AppDbContext>()
            .Database.SqlQueryRaw<string>("SELECT DeletedAtUtc AS Value FROM Automations WHERE DeletedAtUtc IS NOT NULL").ToListAsync();
        Assert.Single(row);
    }

    [Fact]
    public async Task Delete_without_keeping_the_history_removes_the_automation_and_the_tasks_it_generated()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, columnId) = await CreateBoardAsync(client);
        var id = IdOf(await CreateOkAsync(client, Doc("Pesquisa", boardId)));
        var other = IdOf(await CreateOkAsync(client, Doc("Outra", boardId)));
        var cardId = await SeedLinkedTasksAsync(factory, id, boardId, columnId);
        var manual = await ReadAsync(await client.PostAsJsonAsync($"/api/v1/boards/{boardId}/cards", new { columnId, title = "Manual" }));

        var deleted = await client.SendAsync(DeleteRequest(id, new { confirm = true, keepHistory = false }));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await (await client.GetAsync($"/api/v1/boards/{boardId}/cards/{cardId}")).AssertProblemAsync(HttpStatusCode.NotFound, "Card.NotFound");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/boards/{boardId}/cards/{manual.GetProperty("id").GetGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Url}/{other}")).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ExtendFile.Noctua.Infrastructure.Context.AppDbContext>();
        Assert.Equal(1, await context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Automations WHERE Name = 'Outra'").SingleAsync());
        Assert.Equal(0, await context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Automations WHERE Name = 'Pesquisa'").SingleAsync());
        Assert.Equal(0, await context.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM TodoItems").SingleAsync());
    }

    /// <summary>Cria, como faria a entrega de resultados, um cartão e um item vinculados à automação.</summary>
    private static async Task<Guid> SeedLinkedTasksAsync(NoctuaWebApplicationFactory factory, Guid automationId, Guid boardId, Guid columnId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var content = TaskContent.Create("Gerada", null, null, null, null, null, Guid.NewGuid(), automationId).Value;

        var card = DomainBoardCard.Create(boardId, columnId, content, 1024, FakeClock.DefaultNow);
        await unitOfWork.CardRepository.AddAsync(card);

        var list = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList.Create("Lista", FakeClock.DefaultNow).Value;
        await unitOfWork.TodoListRepository.AddAsync(list);
        await unitOfWork.TodoItemRepository.AddAsync(TodoItemAggregate.Create(list.Id, content, 1024, FakeClock.DefaultNow));
        await unitOfWork.CommitAsync();
        return card.Id;
    }

    // ---------- 4.6 listagem

    [Fact]
    public async Task List_filters_by_status_tag_and_name_and_paginates()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, _) = await CreateBoardAsync(client);
        await CreateOkAsync(client, Doc("Pesquisa diária", boardId));
        var tagged = Doc("Plano semanal", boardId);
        tagged["tags"] = new[] { "kerdos" };
        var plan = await CreateOkAsync(client, tagged);
        await CreateOkAsync(client, Doc("Atualizar planilha", boardId));
        await ActivateAsync(client, IdOf(plan));

        async Task<string[]> Names(string query)
            => (await ReadAsync(await client.GetAsync($"{Url}{query}"))).GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToArray();

        Assert.Equal(["Atualizar planilha", "Pesquisa diária", "Plano semanal"], await Names(""));
        Assert.Equal(["Plano semanal"], await Names("?status=Active"));
        Assert.Equal(["Atualizar planilha", "Pesquisa diária"], await Names("?status=Draft"));
        Assert.Equal(["Plano semanal"], await Names("?tag=KERDOS"));
        Assert.Equal(["Pesquisa diária"], await Names("?search=diária"));
        Assert.Equal(["Plano semanal"], await Names("?page=2&pageSize=2"));
        var page = await ReadAsync(await client.GetAsync($"{Url}?pageSize=2"));
        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, page.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task List_items_are_summaries_with_the_counts_and_alert_flag()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateOkAsync(client, Doc("Resumo", steps: [Step("a", links: [Link("b")]), Step("b")], triggers: [ManualTrigger, new { schedule = new { type = "Interval", everyMinutes = 30 } }]));

        var item = (await ReadAsync(await client.GetAsync(Url))).GetProperty("items")[0];

        Assert.Equal(2, item.GetProperty("stepCount").GetInt32());
        Assert.Equal(2, item.GetProperty("triggerCount").GetInt32());
        Assert.False(item.GetProperty("hasUnrestrictedStep").GetBoolean());
        Assert.False(item.TryGetProperty("definition", out _));
    }

    [Fact]
    public async Task Get_returns_the_definition_and_unknown_ids_are_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var created = await CreateReadyAsync(client);

        var loaded = await ReadAsync(await client.GetAsync($"{Url}/{IdOf(created)}"));

        Assert.Equal(IdOf(created), IdOf(loaded));
        Assert.Equal(1, loaded.GetProperty("definition").GetProperty("steps").GetArrayLength());
        Assert.Empty(Problems(loaded));
        await (await client.GetAsync($"{Url}/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
    }

    [Fact]
    public async Task Routes_require_the_access_token()
    {
        using var factory = NewFactory();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Url}/templates")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Url, Doc())).StatusCode);
    }
}
