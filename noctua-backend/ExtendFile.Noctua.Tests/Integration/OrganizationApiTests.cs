using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Pastas, etiquetas, ações em lote e filtros (RN-A17 a RN-A22), pela API, com SQLite real.</summary>
public class OrganizationApiTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await _kit.SetLimitsAsync();
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private HttpClient Client => _kit.Client;

    private static Guid IdOf(JsonElement element) => element.GetProperty("id").GetGuid();

    private async Task<JsonElement> CreateFolderAsync(string name, Guid? parentId = null)
        => await ReadAsync(await Client.PostAsJsonAsync("/api/v1/folders", new { name, parentId }));

    private async Task<JsonElement> TreeAsync() => await ReadAsync(await Client.GetAsync("/api/v1/folders"));

    private async Task<JsonElement> TagsAsync() => await ReadAsync(await Client.GetAsync("/api/v1/tags"));

    private async Task<Guid> TagIdAsync(string name)
        => (await TagsAsync()).EnumerateArray().Single(t => string.Equals(t.GetProperty("name").GetString(), name, StringComparison.OrdinalIgnoreCase)).GetProperty("id").GetGuid();

    private async Task<HttpResponseMessage> BulkAsync(object selector, object action)
        => await Client.PostAsJsonAsync("/api/v1/automations/bulk", new { selector, action });

    private async Task<JsonElement> BulkOkAsync(object selector, object action) => await ReadAsync(await BulkAsync(selector, action));

    private static object Ids(params Guid[] ids) => new { kind = "Ids", ids };

    private static object InFolder(Guid folderId, bool subfolders = true) => new { kind = "Folder", folderId, includeSubfolders = subfolders };

    private async Task MoveAsync(Guid folderId, params Guid[] automations)
        => Assert.Equal(automations.Length, (await BulkOkAsync(Ids(automations), new { kind = "Move", folderId })).GetProperty("done").GetInt32());

    private async Task<string[]> NamesAsync(string query)
    {
        var page = await ReadAsync(await Client.GetAsync("/api/v1/automations" + query));
        return page.GetProperty("items").EnumerateArray().Select(a => a.GetProperty("name").GetString()!).Order().ToArray();
    }

    private async Task DeleteAutomationAsync(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/automations/{id}") { Content = JsonContent.Create(new { confirm = true, keepHistory = false }) };
        Assert.Equal(HttpStatusCode.NoContent, (await Client.SendAsync(request)).StatusCode);
    }

    /// <summary>Erros de validação voltam como 400 com o código do erro como chave.</summary>
    private static async Task AssertInvalidAsync(HttpResponseMessage response, string code)
        => Assert.Contains(code, (await ErrorsAsync(response)).Keys);

    private static string[] Results(JsonElement bulk, string outcome)
        => bulk.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("outcome").GetString() == outcome).Select(i => i.GetProperty("name").GetString()!).Order().ToArray();

    // ---------- 2.1 pastas

    [Fact]
    public async Task Folder_rules_are_enforced_with_the_right_status_codes()
    {
        var projects = await CreateFolderAsync("Projetos");
        var kerdos = await CreateFolderAsync("Kerdos", IdOf(projects));
        var plan = await CreateFolderAsync("Plano", IdOf(kerdos));

        Assert.Equal("Projetos/Kerdos/Plano", plan.GetProperty("path").GetString());
        await (await Client.PostAsJsonAsync("/api/v1/folders", new { name = "kerdos", parentId = IdOf(projects) })).AssertProblemAsync(HttpStatusCode.Conflict, "Folder.NameInUse");
        await AssertInvalidAsync(await Client.PostAsJsonAsync("/api/v1/folders", new { name = "Quarto", parentId = IdOf(plan) }), "Folder.Depth");
        await AssertInvalidAsync(await Client.PostAsJsonAsync("/api/v1/folders", new { name = "A/B" }), "Folder.Name");
        await (await Client.PostAsJsonAsync("/api/v1/folders", new { name = "X", parentId = Guid.NewGuid() })).AssertProblemAsync(HttpStatusCode.NotFound, "Folder.Parent.NotFound");
        await (await Client.PutAsJsonAsync($"/api/v1/folders/{IdOf(projects)}/parent", new { parentId = IdOf(plan) })).AssertProblemAsync(HttpStatusCode.Conflict, "Folder.Cycle");
        await (await Client.PutAsJsonAsync($"/api/v1/folders/{Guid.NewGuid()}/name", new { name = "Y" })).AssertProblemAsync(HttpStatusCode.NotFound, "Folder.NotFound");
        await (await Client.DeleteAsync($"/api/v1/folders/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "Folder.NotFound");
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/v1/folders", (object?)null)).StatusCode);
    }

    [Fact]
    public async Task Renaming_and_moving_recalculate_the_whole_branch_and_the_tree_is_returned_nested_with_counts()
    {
        var projects = await CreateFolderAsync("Projetos");
        var kerdos = await CreateFolderAsync("Kerdos", IdOf(projects));
        var plan = await CreateFolderAsync("Plano", IdOf(kerdos));
        var other = await CreateFolderAsync("Outra");
        var a = await _kit.CreateAutomationAsync(activate: false);
        var b = await _kit.CreateAutomationAsync(activate: false);
        var c = await _kit.CreateAutomationAsync(activate: false);
        await MoveAsync(IdOf(kerdos), a);
        await MoveAsync(IdOf(plan), b);

        await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/folders/{IdOf(kerdos)}/name", new { name = "Kerdos App" }));
        await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/folders/{IdOf(kerdos)}/parent", new { parentId = IdOf(other) }));

        var tree = await TreeAsync();
        var roots = tree.GetProperty("folders").EnumerateArray().ToDictionary(f => f.GetProperty("name").GetString()!);
        var moved = roots["Outra"].GetProperty("children")[0];
        Assert.Equal("Outra/Kerdos App", moved.GetProperty("path").GetString());
        Assert.Equal("Outra/Kerdos App/Plano", moved.GetProperty("children")[0].GetProperty("path").GetString());
        Assert.Equal(3, moved.GetProperty("children")[0].GetProperty("depth").GetInt32());
        Assert.Equal((1, 2), (moved.GetProperty("automationCount").GetInt32(), moved.GetProperty("totalAutomationCount").GetInt32()));
        Assert.Equal(0, roots["Projetos"].GetProperty("children").GetArrayLength());
        Assert.Equal((1, 3), (tree.GetProperty("unfiledCount").GetInt32(), tree.GetProperty("totalCount").GetInt32()));
        Assert.NotEqual(Guid.Empty, c);
    }

    [Fact]
    public async Task Deleting_a_folder_with_four_automations_and_subfolders_lifts_everything_to_the_parent_and_deletes_nothing()
    {
        var projects = await CreateFolderAsync("Projetos");
        var kerdos = await CreateFolderAsync("Kerdos", IdOf(projects));
        var plan = await CreateFolderAsync("Plano", IdOf(kerdos));
        var inside = new List<Guid>();
        for (var i = 0; i < 4; i++)
            inside.Add(await _kit.CreateAutomationAsync(name: $"Dentro {i}", activate: false));
        var deeper = await _kit.CreateAutomationAsync(name: "Na subpasta", activate: false);
        await MoveAsync(IdOf(kerdos), inside.ToArray());
        await MoveAsync(IdOf(plan), deeper);

        var response = await ReadAsync(await Client.DeleteAsync($"/api/v1/folders/{IdOf(kerdos)}"));

        Assert.Equal(IdOf(projects), response.GetProperty("movedTo").GetGuid());
        Assert.Equal((4, 1), (response.GetProperty("movedAutomations").GetInt32(), response.GetProperty("movedFolders").GetInt32()));
        var tree = (await TreeAsync()).GetProperty("folders");
        var lifted = tree[0].GetProperty("children")[0];
        Assert.Equal("Projetos/Plano", lifted.GetProperty("path").GetString());
        Assert.Equal(2, lifted.GetProperty("depth").GetInt32());
        Assert.Equal(["Dentro 0", "Dentro 1", "Dentro 2", "Dentro 3"], await NamesAsync($"?folderId={IdOf(projects)}&includeSubfolders=false"));
        Assert.Equal(["Na subpasta"], await NamesAsync($"?folderId={IdOf(plan)}"));
        Assert.Equal(5, (await ReadAsync(await Client.GetAsync("/api/v1/automations"))).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Deleting_a_root_folder_sends_the_content_to_the_root()
    {
        var folder = await CreateFolderAsync("Solta");
        var automation = await _kit.CreateAutomationAsync(name: "Solta", activate: false);
        await MoveAsync(IdOf(folder), automation);

        var response = await ReadAsync(await Client.DeleteAsync($"/api/v1/folders/{IdOf(folder)}"));

        Assert.Equal(JsonValueKind.Null, response.GetProperty("movedTo").ValueKind);
        Assert.Equal(["Solta"], await NamesAsync("?unfiled=true"));
        Assert.Equal(JsonValueKind.Null, (await _kit.GetAutomationAsync(automation)).GetProperty("folderId").ValueKind);
    }

    // ---------- 2.2 etiquetas

    [Fact]
    public async Task Equivalent_spellings_reuse_the_registered_tag_and_the_list_counts_automations()
    {
        await _kit.CreateAutomationAsync(name: "Um", tags: ["Kerdos", "ia"], activate: false);
        await _kit.CreateAutomationAsync(name: "Dois", tags: [" kerdos "], activate: false);
        await _kit.CreateAutomationAsync(name: "Tres", tags: ["KERDOS"], activate: false);

        var tags = (await TagsAsync()).EnumerateArray().Select(t => $"{t.GetProperty("name").GetString()}={t.GetProperty("automationCount").GetInt32()}").ToArray();

        Assert.Equal(["ia=1", "Kerdos=3"], tags);
        Assert.Equal(["Dois", "Tres", "Um"], await NamesAsync("?tag=kerdos"));
        var summary = (await ReadAsync(await Client.GetAsync("/api/v1/automations?search=Dois"))).GetProperty("items")[0];
        Assert.Equal(["Kerdos"], summary.GetProperty("tags").EnumerateArray().Select(t => t.GetString()!).ToArray());
    }

    [Fact]
    public async Task Renaming_and_coloring_a_tag_follow_the_rules()
    {
        await _kit.CreateAutomationAsync(name: "Um", tags: ["kerdos", "financas"], activate: false);
        var kerdos = await TagIdAsync("kerdos");

        var colored = await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/tags/{kerdos}", new { color = "#3a7bd5" }));
        await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/tags/{kerdos}", new { name = "KERDOS" }));
        var cleared = await ReadAsync(await Client.PutAsJsonAsync($"/api/v1/tags/{kerdos}", new { color = "" }));

        Assert.Equal("#3A7BD5", colored.GetProperty("color").GetString());
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("color").ValueKind);
        Assert.Equal("KERDOS", cleared.GetProperty("name").GetString());
        await AssertInvalidAsync(await Client.PutAsJsonAsync($"/api/v1/tags/{kerdos}", new { color = "azul" }), "Tag.Color");
        await (await Client.PutAsJsonAsync($"/api/v1/tags/{kerdos}", new { name = " Financas " })).AssertProblemAsync(HttpStatusCode.Conflict, "Tag.NameInUse");
        await AssertInvalidAsync(await Client.PutAsJsonAsync($"/api/v1/tags/{kerdos}", new { name = new string('x', 31) }), "Tag.Name");
        await (await Client.PutAsJsonAsync($"/api/v1/tags/{Guid.NewGuid()}", new { name = "x" })).AssertProblemAsync(HttpStatusCode.NotFound, "Tag.NotFound");
    }

    [Fact]
    public async Task Merging_moves_the_automations_without_duplicating_and_removes_the_source()
    {
        var onlySource = await _kit.CreateAutomationAsync(name: "So origem", tags: ["financas"], activate: false);
        var both = await _kit.CreateAutomationAsync(name: "Ambas", tags: ["financas", "finanças"], activate: false);
        var onlyTarget = await _kit.CreateAutomationAsync(name: "So destino", tags: ["finanças"], activate: false);
        var source = await TagIdAsync("financas");
        var target = await TagIdAsync("finanças");

        var merged = await ReadAsync(await Client.PostAsJsonAsync($"/api/v1/tags/{source}/merge", new { targetId = target }));

        Assert.Equal(("finanças", 3), (merged.GetProperty("name").GetString(), merged.GetProperty("automationCount").GetInt32()));
        var tags = (await TagsAsync()).EnumerateArray().Select(t => t.GetProperty("name").GetString()!).ToArray();
        Assert.Equal(["finanças"], tags);
        foreach (var id in new[] { onlySource, both, onlyTarget })
            Assert.Equal(["finanças"], (await _kit.GetAutomationAsync(id)).GetProperty("definition").GetProperty("tags").EnumerateArray().Select(t => t.GetString()!).ToArray());
        await AssertInvalidAsync(await Client.PostAsJsonAsync($"/api/v1/tags/{target}/merge", new { targetId = target }), "Tag.Merge");
        await (await Client.PostAsJsonAsync($"/api/v1/tags/{Guid.NewGuid()}/merge", new { targetId = target })).AssertProblemAsync(HttpStatusCode.NotFound, "Tag.NotFound");
    }

    // ---------- 2.3 lote

    [Fact]
    public async Task Activating_a_folder_in_bulk_is_partial_and_reports_each_automation()
    {
        var folder = await CreateFolderAsync("Kerdos");
        var ready = new List<Guid>();
        for (var i = 0; i < 4; i++)
            ready.Add(await _kit.CreateAutomationAsync(name: $"Pronta {i}", activate: false));
        var broken = await _kit.CreateAutomationAsync(name: "Sem gatilho", triggers: [], activate: false);
        var alreadyActive = await _kit.CreateAutomationAsync(name: "Ja ativa");
        await MoveAsync(IdOf(folder), [.. ready, broken, alreadyActive]);

        var result = await BulkOkAsync(InFolder(IdOf(folder)), new { kind = "Activate" });

        Assert.Equal((6, 4, 1, 1), (result.GetProperty("total").GetInt32(), result.GetProperty("done").GetInt32(), result.GetProperty("skipped").GetInt32(), result.GetProperty("failed").GetInt32()));
        Assert.Equal(["Sem gatilho"], Results(result, "Failed"));
        Assert.Equal(["Ja ativa"], Results(result, "Skipped"));
        var failure = result.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("outcome").GetString() == "Failed");
        Assert.Contains("gatilho", failure.GetProperty("message").GetString());
        foreach (var id in ready)
            Assert.Equal("Active", await _kit.AutomationStatusAsync(id));
        Assert.Equal("Draft", await _kit.AutomationStatusAsync(broken));
    }

    [Fact]
    public async Task Pausing_a_folder_includes_subfolders_and_never_interrupts_a_run_in_progress()
    {
        var kerdos = await CreateFolderAsync("Kerdos");
        var sub = await CreateFolderAsync("Plano", IdOf(kerdos));
        var other = await CreateFolderAsync("Outra");
        var inKerdos = await _kit.CreateAutomationAsync(name: "Na pasta");
        var inSub = await _kit.CreateAutomationAsync(name: "Na subpasta");
        var inOther = await _kit.CreateAutomationAsync(name: "Em outra");
        var draft = await _kit.CreateAutomationAsync(name: "Rascunho", activate: false);
        await MoveAsync(IdOf(kerdos), inKerdos, draft);
        await MoveAsync(IdOf(sub), inSub);
        await MoveAsync(IdOf(other), inOther);
        var run = await ReadAsync(await Client.PostAsJsonAsync($"/api/v1/automations/{inKerdos}/run-now", new { }));

        var result = await BulkOkAsync(InFolder(IdOf(kerdos)), new { kind = "Pause" });

        Assert.Equal((2, 1), (result.GetProperty("done").GetInt32(), result.GetProperty("skipped").GetInt32()));
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(inKerdos));
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(inSub));
        Assert.Equal("Active", await _kit.AutomationStatusAsync(inOther));
        Assert.Equal("Draft", await _kit.AutomationStatusAsync(draft));
        Assert.Equal("Queued", (await ReadAsync(await Client.GetAsync($"/api/v1/runs/{IdOf(run)}"))).GetProperty("state").GetString());

        var withoutSubfolders = await BulkOkAsync(InFolder(IdOf(kerdos), subfolders: false), new { kind = "Activate" });
        Assert.Equal(["Na pasta", "Rascunho"], Results(withoutSubfolders, "Done"));
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(inSub));
    }

    [Fact]
    public async Task Moving_in_bulk_changes_the_folder_without_creating_a_version_and_reports_the_ones_already_there()
    {
        var folder = await CreateFolderAsync("Kerdos");
        var active = await _kit.CreateAutomationAsync(name: "Ativa");
        var draft = await _kit.CreateAutomationAsync(name: "Rascunho", activate: false);
        await MoveAsync(IdOf(folder), draft);

        var result = await BulkOkAsync(Ids(active, draft), new { kind = "Move", folderId = IdOf(folder) });
        var back = await BulkOkAsync(Ids(active, draft), new { kind = "Move" });

        Assert.Equal(["Ativa"], Results(result, "Done"));
        Assert.Equal(["Rascunho"], Results(result, "Skipped"));
        Assert.Equal(2, back.GetProperty("done").GetInt32());
        Assert.Equal(1, (await _kit.GetAutomationAsync(active)).GetProperty("currentVersion").GetInt32());
        Assert.Equal(["Ativa", "Rascunho"], await NamesAsync("?unfiled=true"));
        var versions = await ReadAsync(await Client.GetAsync($"/api/v1/automations/{active}/versions"));
        Assert.Equal(1, versions.GetArrayLength());
    }

    [Fact]
    public async Task Tagging_in_bulk_is_idempotent_and_creates_a_version_only_for_automations_already_activated()
    {
        var active = await _kit.CreateAutomationAsync(name: "Ativa");
        var draft = await _kit.CreateAutomationAsync(name: "Rascunho", activate: false);

        var added = await BulkOkAsync(Ids(active, draft), new { kind = "AddTag", tag = "  Kerdos " });
        var again = await BulkOkAsync(Ids(active, draft), new { kind = "AddTag", tag = "kerdos" });
        var tags = await TagsAsync();

        Assert.Equal(2, added.GetProperty("done").GetInt32());
        Assert.Equal(2, again.GetProperty("skipped").GetInt32());
        Assert.Equal(["Kerdos=2"], tags.EnumerateArray().Select(t => $"{t.GetProperty("name").GetString()}={t.GetProperty("automationCount").GetInt32()}").ToArray());
        Assert.Equal(2, (await _kit.GetAutomationAsync(active)).GetProperty("currentVersion").GetInt32());
        Assert.Equal(0, (await _kit.GetAutomationAsync(draft)).GetProperty("currentVersion").GetInt32());

        var removed = await BulkOkAsync(new { kind = "Tag", tagId = await TagIdAsync("kerdos") }, new { kind = "RemoveTag", tag = "KERDOS" });
        Assert.Equal(2, removed.GetProperty("done").GetInt32());
        Assert.Equal(3, (await _kit.GetAutomationAsync(active)).GetProperty("currentVersion").GetInt32());
        Assert.Equal(0, (await TagsAsync()).EnumerateArray().Single().GetProperty("automationCount").GetInt32());
    }

    [Fact]
    public async Task Bulk_requests_are_validated_and_unknown_targets_are_404()
    {
        var automation = await _kit.CreateAutomationAsync(activate: false);

        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync(Ids(), new { kind = "Pause" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync(Ids(automation), new { kind = "AddTag" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync(Ids(automation), new { kind = "AddTag", tag = new string('x', 31) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync(Ids(automation), new { kind = "Delete" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BulkAsync(new { kind = "Folder" }, new { kind = "Pause" })).StatusCode);
        await (await BulkAsync(InFolder(Guid.NewGuid()), new { kind = "Pause" })).AssertProblemAsync(HttpStatusCode.NotFound, "Folder.NotFound");
        await (await BulkAsync(new { kind = "Tag", tagId = Guid.NewGuid() }, new { kind = "Pause" })).AssertProblemAsync(HttpStatusCode.NotFound, "Tag.NotFound");
        await (await BulkAsync(Ids(automation), new { kind = "Move", folderId = Guid.NewGuid() })).AssertProblemAsync(HttpStatusCode.NotFound, "Folder.Parent.NotFound");
        await (await BulkAsync(Ids(automation), new { kind = "RemoveTag", tag = "inexistente" })).AssertProblemAsync(HttpStatusCode.NotFound, "Tag.NotFound");
        var unknown = await BulkOkAsync(Ids(Guid.NewGuid()), new { kind = "Pause" });
        Assert.Equal(0, unknown.GetProperty("total").GetInt32());
    }

    // ---------- 2.4 filtros

    [Fact]
    public async Task Listing_filters_by_folder_with_or_without_subfolders_and_combine_with_tag_and_status()
    {
        var projects = await CreateFolderAsync("Projetos");
        var kerdos = await CreateFolderAsync("Kerdos", IdOf(projects));
        var a = await _kit.CreateAutomationAsync(name: "A", tags: ["kerdos"]);
        var b = await _kit.CreateAutomationAsync(name: "B", tags: ["kerdos"], activate: false);
        var c = await _kit.CreateAutomationAsync(name: "C");
        await MoveAsync(IdOf(projects), a);
        await MoveAsync(IdOf(kerdos), b);

        Assert.Equal(["A", "B"], await NamesAsync($"?folderId={IdOf(projects)}"));
        Assert.Equal(["A"], await NamesAsync($"?folderId={IdOf(projects)}&includeSubfolders=false"));
        Assert.Equal(["B"], await NamesAsync($"?folderId={IdOf(kerdos)}"));
        Assert.Equal(["A", "B"], await NamesAsync($"?folderId={IdOf(projects)}&tag=KERDOS"));
        Assert.Equal(["A"], await NamesAsync($"?folderId={IdOf(projects)}&tag=kerdos&status=Active"));
        Assert.Equal(["C"], await NamesAsync("?unfiled=true"));
        Assert.Empty(await NamesAsync($"?folderId={Guid.NewGuid()}"));
        Assert.NotEqual(Guid.Empty, c);
    }

    [Fact]
    public async Task History_filters_by_folder_with_subfolders_combined_with_tag_state_and_period()
    {
        var projects = await CreateFolderAsync("Projetos");
        var kerdos = await CreateFolderAsync("Kerdos", IdOf(projects));
        var inProjects = await _kit.CreateAutomationAsync(name: "A", tags: ["kerdos"], steps: [Step("pesquisa")]);
        var inKerdos = await _kit.CreateAutomationAsync(name: "B", tags: ["kerdos"], steps: [Step("pesquisa")]);
        var elsewhere = await _kit.CreateAutomationAsync(name: "C", tags: ["kerdos"], steps: [Step("pesquisa")]);
        await MoveAsync(IdOf(projects), inProjects);
        await MoveAsync(IdOf(kerdos), inKerdos);
        _kit.Executor.Script("pesquisa",
            StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "erro")),
            StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "erro")));

        async Task<Guid> RunAsync(Guid automation)
        {
            var run = IdOf(await ReadAsync(await Client.PostAsJsonAsync($"/api/v1/automations/{automation}/run-now", new { })));
            await _kit.AdvanceAsync(run);
            return run;
        }

        var failedInProjects = await RunAsync(inProjects);
        var failedInKerdos = await RunAsync(inKerdos);
        var completedElsewhere = await RunAsync(elsewhere);

        async Task<Guid[]> History(string query)
            => (await ReadAsync(await Client.GetAsync("/api/v1/runs" + query))).GetProperty("items").EnumerateArray().Select(IdOf).Order().ToArray();

        Assert.Equal(new[] { failedInProjects, failedInKerdos }.Order(), await History($"?folderId={IdOf(projects)}"));
        Assert.Equal([failedInProjects], await History($"?folderId={IdOf(projects)}&includeSubfolders=false"));
        Assert.Equal([failedInKerdos], await History($"?folderId={IdOf(kerdos)}"));
        Assert.Equal(new[] { failedInProjects, failedInKerdos }.Order(), await History($"?folderId={IdOf(projects)}&state=Failed&tag=kerdos"));
        Assert.Empty(await History($"?folderId={IdOf(projects)}&state=Completed"));
        Assert.Equal([completedElsewhere], await History("?state=Completed&tag=kerdos"));
        Assert.Empty(await History($"?folderId={IdOf(projects)}&state=Failed&from=2026-12-18T00:00:00Z"));
        Assert.Empty(await History($"?folderId={Guid.NewGuid()}"));
    }

    // ---------- 3.2 exportação e importação

    private static async Task<(JsonElement Root, byte[] Bytes)> ExportAsync(HttpClient client, Guid automationId)
    {
        var response = await PortabilityTestKit.ExportAsync(client, new { automationIds = new[] { automationId } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        using var json = JsonDocument.Parse(bytes);
        return (json.RootElement.Clone(), bytes);
    }

    private static byte[] WithFolder(byte[] package, string? folder)
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(package)!.AsObject();
        root["automations"]![0]!["definition"]!.AsObject()["folder"] = folder;
        return Encoding.UTF8.GetBytes(root.ToJsonString());
    }

    [Fact]
    public async Task Export_carries_the_tags_by_name_and_the_folder_as_a_relative_path()
    {
        var projects = await CreateFolderAsync("Projetos");
        var kerdos = await CreateFolderAsync("Kerdos", IdOf(projects));
        var automation = await _kit.CreateAutomationAsync(name: "Exportada", tags: ["Kerdos", "ia"], activate: false);
        await MoveAsync(IdOf(kerdos), automation);

        var (root, _) = await ExportAsync(Client, automation);

        var definition = root.GetProperty("automations")[0].GetProperty("definition");
        Assert.Equal(2, root.GetProperty("formatVersion").GetInt32());
        Assert.Equal("Projetos/Kerdos", definition.GetProperty("folder").GetString());
        Assert.Equal(["ia", "Kerdos"], definition.GetProperty("tags").EnumerateArray().Select(t => t.GetString()!).ToArray());
    }

    [Fact]
    public async Task Importing_a_package_with_a_new_folder_lists_it_in_the_summary_and_creates_only_what_is_missing()
    {
        var projects = await CreateFolderAsync("Projetos");
        var source = await _kit.CreateAutomationAsync(name: "Importada", tags: ["Kerdos"], activate: false);
        var (_, bytes) = await ExportAsync(Client, source);
        await DeleteAutomationAsync(source);
        var package = WithFolder(bytes, "Projetos/Kerdos/Plano");
        var treeBefore = await TreeAsync();

        var analysis = await ReadAsync(await AnalyzeAsync(Client, package));

        var folders = analysis.GetProperty("folders").EnumerateArray().Select(f => $"{f.GetProperty("path").GetString()}:{f.GetProperty("isNew").GetBoolean()}").ToArray();
        Assert.Equal(["Projetos:False", "Projetos/Kerdos:True", "Projetos/Kerdos/Plano:True"], folders);
        Assert.Equal("Projetos/Kerdos/Plano", analysis.GetProperty("automations")[0].GetProperty("folder").GetString());
        Assert.Equal(treeBefore.ToString(), (await TreeAsync()).ToString());

        var result = await ReadAsync(await ConfirmAsync(Client, package));

        Assert.Equal(["Projetos/Kerdos", "Projetos/Kerdos/Plano"], result.GetProperty("createdFolders").EnumerateArray().Select(f => f.GetString()!).ToArray());
        var created = result.GetProperty("createdAutomations")[0];
        var automation = await _kit.GetAutomationAsync(created.GetProperty("id").GetGuid());
        Assert.Equal("Draft", automation.GetProperty("status").GetString());
        Assert.Equal(["Kerdos"], automation.GetProperty("definition").GetProperty("tags").EnumerateArray().Select(t => t.GetString()!).ToArray());
        var plan = (await TreeAsync()).GetProperty("folders")[0].GetProperty("children")[0].GetProperty("children")[0];
        Assert.Equal(automation.GetProperty("folderId").GetGuid(), IdOf(plan));
        Assert.Equal(IdOf(projects), (await TreeAsync()).GetProperty("folders")[0].GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Importing_into_an_existing_folder_reuses_it_and_never_moves_an_automation_that_already_exists()
    {
        var kerdos = await CreateFolderAsync("Kerdos");
        var existing = await _kit.CreateAutomationAsync(name: "Ja existe", activate: false);
        var (_, bytes) = await ExportAsync(Client, existing);
        var package = WithFolder(bytes, "kerdos");

        var renamed = Encoding.UTF8.GetBytes(System.Text.Json.Nodes.JsonNode.Parse(package)!.AsObject().Do(root => root["automations"]![0]!["name"] = "Nova").ToJsonString());
        var analysis = await ReadAsync(await AnalyzeAsync(Client, renamed));
        Assert.Equal(["Kerdos:False"], analysis.GetProperty("folders").EnumerateArray().Select(f => $"{f.GetProperty("path").GetString()}:{f.GetProperty("isNew").GetBoolean()}").ToArray());

        var replaced = await ReadAsync(await ConfirmAsync(Client, package, decisions: [new { kind = "Automation", name = "Ja existe", action = "Replace" }]));
        Assert.Equal(0, replaced.GetProperty("createdFolders").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, (await _kit.GetAutomationAsync(existing)).GetProperty("folderId").ValueKind);
        Assert.Contains(replaced.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("não a move"));

        var copied = await ReadAsync(await ConfirmAsync(Client, package, decisions: [new { kind = "Automation", name = "Ja existe", action = "Copy", newName = "Cópia" }]));
        var copy = await _kit.GetAutomationAsync(copied.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid());
        Assert.Equal(IdOf(kerdos), copy.GetProperty("folderId").GetGuid());
        Assert.Single((await TreeAsync()).GetProperty("folders").EnumerateArray());
    }

    [Fact]
    public async Task Packages_without_a_folder_and_packages_with_an_invalid_one_behave()
    {
        var source = await _kit.CreateAutomationAsync(name: "Sem pasta", activate: false);
        var (_, bytes) = await ExportAsync(Client, source);
        await DeleteAutomationAsync(source);

        var invalid = await ErrorsAsync(await AnalyzeAsync(Client, WithFolder(bytes, "A/B/C/D")));
        var empty = await ErrorsAsync(await AnalyzeAsync(Client, WithFolder(bytes, "A//B")));
        var plain = await ReadAsync(await ConfirmAsync(Client, bytes));

        Assert.Contains("automations[0].definition.folder", invalid.Keys);
        Assert.Contains("automations[0].definition.folder", empty.Keys);
        Assert.Equal(0, plain.GetProperty("createdFolders").GetArrayLength());
        Assert.Equal(0, (await TreeAsync()).GetProperty("folders").GetArrayLength());
    }

    [Fact]
    public async Task A_version_1_package_is_still_imported()
    {
        var content = Encoding.UTF8.GetBytes("""{"formatVersion":1,"automations":[{"name":"Antiga","definition":{"tags":["kerdos"]}}]}""");

        var result = await ReadAsync(await ConfirmAsync(Client, content));

        Assert.Equal("Antiga", result.GetProperty("createdAutomations")[0].GetProperty("name").GetString());
        Assert.Equal(["kerdos=1"], (await TagsAsync()).EnumerateArray().Select(t => $"{t.GetProperty("name").GetString()}={t.GetProperty("automationCount").GetInt32()}").ToArray());
    }

    // ---------- 6.2 ponta a ponta

    [Fact]
    public async Task End_to_end_create_folders_import_a_package_with_a_folder_pause_the_folder_in_bulk_and_filter_the_history()
    {
        var projects = await CreateFolderAsync("Projetos");
        var kerdos = await CreateFolderAsync("Kerdos", IdOf(projects));
        var local = await _kit.CreateAutomationAsync(name: "Local", tags: ["kerdos"], steps: [Step("pesquisa")]);
        await MoveAsync(IdOf(kerdos), local);

        var source = await _kit.CreateAutomationAsync(name: "Do pacote", tags: ["Kerdos", "ia"], steps: [Step("pesquisa")], activate: false);
        var (_, bytes) = await ExportAsync(Client, source);
        await DeleteAutomationAsync(source);
        var imported = await ReadAsync(await ConfirmAsync(Client, WithFolder(bytes, "Projetos/Kerdos")));
        var importedId = imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid();
        Assert.Equal(0, imported.GetProperty("createdFolders").GetArrayLength());
        Assert.Equal(IdOf(kerdos), (await _kit.GetAutomationAsync(importedId)).GetProperty("folderId").GetGuid());

        // Importada entra como Rascunho; depois de ativada e executada, a pasta inteira é pausada em lote.
        var activation = await BulkOkAsync(Ids(importedId), new { kind = "Activate" });
        Assert.Equal(1, activation.GetProperty("done").GetInt32());
        _kit.Executor.Script("pesquisa", StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "erro")));
        var run = IdOf(await ReadAsync(await Client.PostAsJsonAsync($"/api/v1/automations/{importedId}/run-now", new { })));
        await _kit.AdvanceAsync(run);

        var paused = await BulkOkAsync(InFolder(IdOf(projects)), new { kind = "Pause" });

        Assert.Equal(2, paused.GetProperty("done").GetInt32());
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(local));
        Assert.Equal("Paused", await _kit.AutomationStatusAsync(importedId));
        var history = await ReadAsync(await Client.GetAsync($"/api/v1/runs?folderId={IdOf(projects)}&state=Failed&tag=kerdos"));
        Assert.Equal([run], history.GetProperty("items").EnumerateArray().Select(IdOf).ToArray());
        var tags = (await TagsAsync()).EnumerateArray().Select(t => $"{t.GetProperty("name").GetString()}={t.GetProperty("automationCount").GetInt32()}").ToArray();
        Assert.Equal(["ia=1", "kerdos=2"], tags);
    }
}

file static class JsonObjectExtensions
{
    public static System.Text.Json.Nodes.JsonObject Do(this System.Text.Json.Nodes.JsonObject node, Action<System.Text.Json.Nodes.JsonObject> action)
    {
        action(node);
        return node;
    }
}
