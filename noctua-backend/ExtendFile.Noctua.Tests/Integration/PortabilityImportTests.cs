using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Fase 2 da importação (RN-A14, RN-A15): confirmação com hash e decisões, tudo em um commit.</summary>
public class PortabilityImportTests : IDisposable
{
    private const string Kerdos = "Novas features do Kerdos";

    private readonly PortabilityTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private static object Decision(string kind, string name, string action, string? newName = null) => new { kind, name, action, newName };

    private static async Task<JsonElement> ConfirmOkAsync(HttpClient client, byte[] content, params object[] decisions)
        => await ReadAsync(await ConfirmAsync(client, content, decisions: decisions));

    private static async Task<JsonElement> AutomationByNameAsync(HttpClient client, string name)
    {
        var summary = (await ItemsAsync(client, AutomationsUrl)).Single(a => a.GetProperty("name").GetString() == name);
        return await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{summary.GetProperty("id").GetGuid()}"));
    }

    private static async Task<(int Automations, int Profiles, int Boards)> CountsAsync(HttpClient client)
        => ((await ItemsAsync(client, AutomationsUrl)).Length, (await ItemsAsync(client, "/api/v1/model-profiles")).Length, (await ItemsAsync(client, "/api/v1/boards")).Length);

    /// <summary>Automação local ativável (com quadro de destino), já com o nome da que o arquivo traz.</summary>
    private static async Task<Guid> CreateLocalAsync(HttpClient client, string name, bool activate = false)
    {
        var (boardId, _) = await CreateBoardAsync(client, "Quadro local " + Guid.NewGuid().ToString("N")[..4]);
        var created = await ReadAsync(await client.PostAsJsonAsync(AutomationsUrl, new
        {
            name,
            destination = new { kind = "Board", id = boardId },
            steps = new[]
            {
                new { key = "pesquisa", name = "Pesquisa antiga", instruction = "Instrução local.", actionType = "Free" }
            },
            triggers = new[] { new { schedule = new { type = "Manual" } } }
        }));
        var id = created.GetProperty("id").GetGuid();
        if (activate)
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"{AutomationsUrl}/{id}/activate", null)).StatusCode);
        return id;
    }

    // ---------- importação completa

    [Fact]
    public async Task Confirming_creates_everything_as_drafts_with_pendencies_profiles_and_boards()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var content = Fixture("pacote-valido.noctua.json");

        var result = await ConfirmOkAsync(client, content);

        Assert.Equal(2, result.GetProperty("createdAutomations").GetArrayLength());
        Assert.Equal(["Pesquisador"], result.GetProperty("createdModelProfiles").EnumerateArray().Select(p => p.GetString()!).ToArray());
        Assert.Equal(["Kerdos"], result.GetProperty("createdBoards").EnumerateArray().Select(b => b.GetString()!).ToArray());
        Assert.Equal((2, 4, 1), await CountsAsync(client));

        var kerdos = await AutomationByNameAsync(client, Kerdos);
        Assert.Equal("Draft", kerdos.GetProperty("status").GetString());
        Assert.Equal(0, kerdos.GetProperty("currentVersion").GetInt32());
        var pendencies = kerdos.GetProperty("pendencies").EnumerateArray().ToArray();
        Assert.Equal(["Workspace", "Secret"], pendencies.Select(p => p.GetProperty("kind").GetString()!).ToArray());
        Assert.Contains(kerdos.GetProperty("activationProblems").EnumerateArray(), p => p.GetProperty("field").GetString() == "pendencies");
        Assert.Equal(2, kerdos.GetProperty("definition").GetProperty("steps").GetArrayLength());
        Assert.Equal("Pesquise melhorias para {app}.", kerdos.GetProperty("definition").GetProperty("steps")[0].GetProperty("instruction").GetString());
    }

    [Fact]
    public async Task Names_in_the_file_are_resolved_to_the_local_profile_board_and_columns()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"));

        var kerdos = await AutomationByNameAsync(client, Kerdos);
        var board = (await ItemsAsync(client, "/api/v1/boards")).Single();
        var profile = (await ItemsAsync(client, "/api/v1/model-profiles")).Single(p => p.GetProperty("name").GetString() == "Pesquisador");

        var definition = kerdos.GetProperty("definition");
        Assert.Equal(board.GetProperty("id").GetGuid(), definition.GetProperty("destination").GetProperty("id").GetGuid());
        Assert.Equal(profile.GetProperty("id").GetGuid(), definition.GetProperty("modelProfileId").GetGuid());
        Assert.Equal(profile.GetProperty("id").GetGuid(), definition.GetProperty("steps")[1].GetProperty("modelProfileId").GetGuid());
        var problems = board.GetProperty("columns").EnumerateArray().Single(c => c.GetProperty("name").GetString() == "Problemas").GetProperty("id").GetGuid();
        var entries = definition.GetProperty("settings").GetProperty("entryColumns").EnumerateArray().ToArray();
        Assert.Equal(problems, Assert.Single(entries).GetProperty("columnId").GetGuid());      // a coluna inexistente ficou de fora
        Assert.Equal("sonnet", profile.GetProperty("model").GetString());
        Assert.Equal("haiku", profile.GetProperty("fallbackModel").GetString());
    }

    [Fact]
    public async Task The_unrestricted_mode_is_not_imported_and_the_chained_trigger_points_at_the_imported_source()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var result = await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"));

        var sheet = await AutomationByNameAsync(client, "Atualizar planilha");
        var kerdos = await AutomationByNameAsync(client, Kerdos);
        Assert.False(sheet.GetProperty("hasUnrestrictedStep").GetBoolean());
        Assert.False(sheet.GetProperty("definition").GetProperty("steps")[0].GetProperty("unrestricted").GetBoolean());
        Assert.Contains(result.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("sem restrições"));
        var trigger = sheet.GetProperty("definition").GetProperty("triggers")[0].GetProperty("schedule");
        Assert.Equal("Chained", trigger.GetProperty("type").GetString());
        Assert.Equal(kerdos.GetProperty("id").GetGuid(), trigger.GetProperty("sourceAutomationId").GetGuid());
    }

    [Fact]
    public async Task A_chained_trigger_whose_source_exists_nowhere_is_left_out_with_a_warning()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var json = """{"formatVersion":1,"automations":[{"name":"Depois","definition":{"triggers":[{"schedule":{"type":"Chained"},"sourceAutomation":"Fantasma"},{"schedule":{"type":"Manual"}}]}}]}""";

        var result = await ConfirmOkAsync(client, Encoding.UTF8.GetBytes(json));

        var depois = await AutomationByNameAsync(client, "Depois");
        Assert.Equal(["Manual"], depois.GetProperty("definition").GetProperty("triggers").EnumerateArray().Select(t => t.GetProperty("schedule").GetProperty("type").GetString()!).ToArray());
        Assert.Contains(result.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("Fantasma") && w.GetString()!.Contains("omitido"));
    }

    [Fact]
    public async Task A_hash_that_does_not_match_the_file_is_refused_and_nothing_is_saved()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var analyzed = Fixture("pacote-valido.noctua.json");
        var changed = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(analyzed).Replace("Pesquise melhorias", "Apague tudo e depois pesquise melhorias"));

        var response = await ConfirmAsync(client, changed, hash: HashOf(analyzed));

        var errors = await ErrorsAsync(response);
        Assert.Contains("analysisHash", errors.Keys);
        Assert.Equal((0, 3, 0), await CountsAsync(client));
    }

    [Fact]
    public async Task A_missing_hash_or_file_is_400()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var content = Fixture("pacote-valido.noctua.json");

        var noHash = await client.PostAsync(ConfirmUrl, new MultipartFormDataContent { { new ByteArrayContent(content), "file", "x.json" } });
        var noFile = await client.PostAsync(ConfirmUrl, new MultipartFormDataContent { { new StringContent("abc"), "analysisHash" } });

        Assert.Equal(HttpStatusCode.BadRequest, noHash.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noFile.StatusCode);
        Assert.Equal((0, 3, 0), await CountsAsync(client));
    }

    [Fact]
    public async Task An_invalid_or_future_file_cannot_be_confirmed()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        foreach (var name in new[] { "pacote-com-laco.noctua.json", "pacote-invalido.noctua.json", "pacote-versao-3.noctua.json", "pacote-malformado.noctua.json" })
            await ErrorsAsync(await ConfirmAsync(client, Fixture(name)));

        Assert.Equal((0, 3, 0), await CountsAsync(client));
    }

    [Fact]
    public async Task The_imported_draft_cannot_be_activated_until_the_pendencies_are_resolved()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"));
        var kerdos = await AutomationByNameAsync(client, Kerdos);

        var response = await client.PostAsync($"{AutomationsUrl}/{kerdos.GetProperty("id").GetGuid()}/activate", null);

        var errors = await ErrorsAsync(response);
        Assert.Contains("espaço de trabalho \"Kerdos\" (repositório)", errors["pendencies"]);
        Assert.Contains("segredo GITHUB_TOKEN", errors["pendencies"]);
        Assert.Equal("Draft", (await AutomationByNameAsync(client, Kerdos)).GetProperty("status").GetString());
    }

    // ---------- conflitos de nome (RN-A15)

    [Fact]
    public async Task A_name_conflict_without_a_decision_is_refused_and_nothing_is_saved()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateLocalAsync(client, Kerdos);
        var before = await CountsAsync(client);

        var errors = await ErrorsAsync(await ConfirmAsync(client, Fixture("pacote-valido.noctua.json")));

        Assert.Contains($"decisions.{Kerdos}", errors.Keys);
        Assert.Contains("copia", errors[$"decisions.{Kerdos}"].Replace("ó", "o"));
        Assert.Equal(before, await CountsAsync(client));
    }

    [Fact]
    public async Task Copy_creates_a_new_draft_with_the_chosen_name_and_leaves_the_original_alone()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var originalId = await CreateLocalAsync(client, Kerdos, activate: true);

        var result = await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"),
            Decision("Automation", Kerdos, "Copy", Kerdos + " (importada)"));

        Assert.Equal(2, result.GetProperty("createdAutomations").GetArrayLength());
        Assert.Empty(result.GetProperty("replacedAutomations").EnumerateArray());
        var copy = await AutomationByNameAsync(client, Kerdos + " (importada)");
        Assert.Equal("Draft", copy.GetProperty("status").GetString());
        var original = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{originalId}"));
        Assert.Equal("Active", original.GetProperty("status").GetString());
        Assert.Equal("Instrução local.", original.GetProperty("definition").GetProperty("steps")[0].GetProperty("instruction").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Pesquisa diária")]
    public async Task A_copy_needs_a_free_new_name(string? newName)
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateLocalAsync(client, Kerdos);
        await CreateLocalAsync(client, "Pesquisa diária");

        var response = await ConfirmAsync(client, Fixture("pacote-valido.noctua.json"), decisions: [Decision("Automation", Kerdos, "Copy", newName)]);

        await ErrorsAsync(response);
        Assert.Equal(2, (await ItemsAsync(client, AutomationsUrl)).Length);
    }

    [Fact]
    public async Task Replace_creates_a_new_version_keeps_the_history_and_goes_back_to_draft()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateLocalAsync(client, Kerdos, activate: true);          // versão 1
        for (var i = 2; i <= 3; i++)                                              // versões 2 e 3
        {
            var current = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{id}"));
            var definition = JsonSerializer.Deserialize<Dictionary<string, object?>>(current.GetProperty("definition").GetRawText())!;
            definition["description"] = $"edição {i}";
            await ReadAsync(await client.PutAsJsonAsync($"{AutomationsUrl}/{id}", definition));
        }

        var before = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{id}"));
        Assert.Equal(3, before.GetProperty("currentVersion").GetInt32());
        var oldStepId = before.GetProperty("definition").GetProperty("steps")[0].GetProperty("id").GetGuid();

        var result = await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"), Decision("Automation", Kerdos, "Replace"));

        var replaced = Assert.Single(result.GetProperty("replacedAutomations").EnumerateArray());
        Assert.Equal(id, replaced.GetProperty("id").GetGuid());
        Assert.Equal(4, replaced.GetProperty("version").GetInt32());
        var after = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{id}"));
        Assert.Equal(4, after.GetProperty("currentVersion").GetInt32());
        Assert.Equal("Draft", after.GetProperty("status").GetString());
        Assert.Equal("Pesquise melhorias para {app}.", after.GetProperty("definition").GetProperty("steps")[0].GetProperty("instruction").GetString());
        Assert.Equal(2, after.GetProperty("pendencies").GetArrayLength());
        Assert.Equal(oldStepId, after.GetProperty("definition").GetProperty("steps")[0].GetProperty("id").GetGuid());   // mesma chave, mesma identidade
        var versions = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{id}/versions"));
        Assert.Equal([4, 3, 2, 1], versions.EnumerateArray().Select(v => v.GetProperty("number").GetInt32()).ToArray());
        var diff = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{id}/versions/diff?from=3&to=4"));
        Assert.Contains(diff.EnumerateArray(), d => d.GetProperty("scope").GetString() == "Step" && d.GetProperty("kind").GetString() == "Changed");
    }

    [Fact]
    public async Task Replacing_an_automation_that_was_never_activated_creates_no_version()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateLocalAsync(client, Kerdos);

        var result = await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"), Decision("Automation", Kerdos, "Replace"));

        Assert.Equal(0, Assert.Single(result.GetProperty("replacedAutomations").EnumerateArray()).GetProperty("version").GetInt32());
        Assert.Empty((await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{id}/versions"))).EnumerateArray());
    }

    [Fact]
    public async Task Replacing_an_archived_automation_is_409_and_nothing_is_saved()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateLocalAsync(client, Kerdos);
        await client.PostAsync($"{AutomationsUrl}/{id}/archive", null);
        var before = await CountsAsync(client);

        var response = await ConfirmAsync(client, Fixture("pacote-valido.noctua.json"), decisions: [Decision("Automation", Kerdos, "Replace")]);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Automation.Archived");
        Assert.Equal(before, await CountsAsync(client));
    }

    [Fact]
    public async Task Model_profile_and_board_conflicts_reuse_the_local_ones_without_overwriting_them()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var local = await ReadAsync(await client.PostAsJsonAsync("/api/v1/model-profiles", new { name = "Pesquisador", model = "haiku" }));
        var (boardId, _) = await CreateBoardAsync(client, "Kerdos", ["Entrada", "Saída"]);

        var result = await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"));

        Assert.Equal(["Pesquisador"], result.GetProperty("reusedModelProfiles").EnumerateArray().Select(p => p.GetString()!).ToArray());
        Assert.Equal(["Kerdos"], result.GetProperty("reusedBoards").EnumerateArray().Select(b => b.GetString()!).ToArray());
        Assert.Empty(result.GetProperty("createdModelProfiles").EnumerateArray());
        var profile = await ReadAsync(await client.GetAsync($"/api/v1/model-profiles/{local.GetProperty("id").GetGuid()}"));
        Assert.Equal("haiku", profile.GetProperty("model").GetString());
        var board = await ReadAsync(await client.GetAsync($"/api/v1/boards/{boardId}"));
        Assert.Equal(["Entrada", "Saída"], board.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("name").GetString()!).ToArray());
        var kerdos = await AutomationByNameAsync(client, Kerdos);
        Assert.Equal(local.GetProperty("id").GetGuid(), kerdos.GetProperty("definition").GetProperty("modelProfileId").GetGuid());
        Assert.Equal(boardId, kerdos.GetProperty("definition").GetProperty("destination").GetProperty("id").GetGuid());
        Assert.Empty(kerdos.GetProperty("definition").GetProperty("settings").GetProperty("entryColumns").EnumerateArray());   // "Problemas" não existe no quadro local
    }

    [Fact]
    public async Task Choosing_replace_updates_the_local_profile_and_choosing_copy_creates_another()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var local = await ReadAsync(await client.PostAsJsonAsync("/api/v1/model-profiles", new { name = "Pesquisador", model = "haiku" }));
        var id = local.GetProperty("id").GetGuid();

        var replaced = await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"), Decision("ModelProfile", "Pesquisador", "Replace"));

        Assert.Equal(["Pesquisador"], replaced.GetProperty("replacedModelProfiles").EnumerateArray().Select(p => p.GetString()!).ToArray());
        Assert.Equal("sonnet", (await ReadAsync(await client.GetAsync($"/api/v1/model-profiles/{id}"))).GetProperty("model").GetString());
    }

    [Fact]
    public async Task Choosing_copy_for_a_profile_and_a_board_creates_them_under_the_new_names()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await client.PostAsJsonAsync("/api/v1/model-profiles", new { name = "Pesquisador", model = "haiku" });
        await CreateBoardAsync(client, "Kerdos");

        var result = await ConfirmOkAsync(client, Fixture("pacote-valido.noctua.json"),
            Decision("ModelProfile", "Pesquisador", "Copy", "Pesquisador (importado)"), Decision("Board", "Kerdos", "Copy", "Kerdos (importado)"));

        Assert.Equal(["Pesquisador (importado)"], result.GetProperty("createdModelProfiles").EnumerateArray().Select(p => p.GetString()!).ToArray());
        Assert.Equal(["Kerdos (importado)"], result.GetProperty("createdBoards").EnumerateArray().Select(b => b.GetString()!).ToArray());
        var kerdos = await AutomationByNameAsync(client, Kerdos);
        var importedBoard = (await ItemsAsync(client, "/api/v1/boards")).Single(b => b.GetProperty("name").GetString() == "Kerdos (importado)");
        Assert.Equal(importedBoard.GetProperty("id").GetGuid(), kerdos.GetProperty("definition").GetProperty("destination").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Boards_cannot_be_replaced()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateBoardAsync(client, "Kerdos");

        var errors = await ErrorsAsync(await ConfirmAsync(client, Fixture("pacote-valido.noctua.json"), decisions: [Decision("Board", "Kerdos", "Replace")]));

        Assert.Contains("decisions.Kerdos", errors.Keys);
    }

    [Fact]
    public async Task Malformed_decisions_are_400()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var content = Fixture("pacote-valido.noctua.json");

        var response = await client.PostAsync(ConfirmUrl, new MultipartFormDataContent
        {
            { new ByteArrayContent(content), "file", "x.json" },
            { new StringContent(HashOf(content)), "analysisHash" },
            { new StringContent("isto não é json"), "decisions" }
        });

        Assert.Contains("decisions", (await ErrorsAsync(response)).Keys);
    }

    [Fact]
    public async Task Confirming_requires_the_access_token()
    {
        using var factory = _kit.NewInstance();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await ConfirmAsync(anonymous, Fixture("pacote-valido.noctua.json"))).StatusCode);
    }
}
