using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Resolução das pendências deixadas pela importação (RN-A13, RN-A14) e ida e volta entre duas instâncias.</summary>
public class PortabilityResolveTests : IDisposable
{
    private const string Kerdos = "Novas features do Kerdos";

    private readonly PortabilityTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private static string Resolve(Guid automationId, Guid pendencyId) => $"{AutomationsUrl}/{automationId}/pendencies/{pendencyId}/resolve";

    private static async Task<JsonElement> ImportedAsync(HttpClient client)
    {
        await ReadAsync(await ConfirmAsync(client, Fixture("pacote-valido.noctua.json")));
        var summary = (await ItemsAsync(client, AutomationsUrl)).Single(a => a.GetProperty("name").GetString() == Kerdos);
        return await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{summary.GetProperty("id").GetGuid()}"));
    }

    private static Guid PendencyId(JsonElement automation, string kind)
        => automation.GetProperty("pendencies").EnumerateArray().Single(p => p.GetProperty("kind").GetString() == kind).GetProperty("id").GetGuid();

    [Fact]
    public async Task Resolving_the_workspace_pendency_makes_the_steps_use_it()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var (workspaceId, _) = await _kit.CreateFolderWorkspaceAsync(client, "Meu Kerdos", repository: true);
        var id = automation.GetProperty("id").GetGuid();

        var resolved = await ReadAsync(await client.PostAsJsonAsync(Resolve(id, PendencyId(automation, "Workspace")), new { workspaceId }));

        Assert.DoesNotContain(resolved.GetProperty("pendencies").EnumerateArray(), p => p.GetProperty("kind").GetString() == "Workspace");
        var steps = resolved.GetProperty("definition").GetProperty("steps");
        Assert.Equal(workspaceId, steps[1].GetProperty("workspaceId").GetGuid());
        Assert.Equal(JsonValueKind.Null, steps[0].TryGetProperty("workspaceId", out var none) ? none.ValueKind : JsonValueKind.Null);
        Assert.Single(resolved.GetProperty("pendencies").EnumerateArray());
    }

    [Fact]
    public async Task A_pendency_that_expects_a_repository_refuses_a_plain_folder()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var (folderId, _) = await _kit.CreateFolderWorkspaceAsync(client, "Pasta comum", repository: false);

        var errors = await ErrorsAsync(await client.PostAsJsonAsync(Resolve(automation.GetProperty("id").GetGuid(), PendencyId(automation, "Workspace")), new { workspaceId = folderId }));

        Assert.Contains("repositório", errors["workspaceId"]);
        var after = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{automation.GetProperty("id").GetGuid()}"));
        Assert.Equal(2, after.GetProperty("pendencies").GetArrayLength());
    }

    [Fact]
    public async Task A_missing_or_unknown_workspace_is_400()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var url = Resolve(automation.GetProperty("id").GetGuid(), PendencyId(automation, "Workspace"));

        Assert.Contains("workspaceId", (await ErrorsAsync(await client.PostAsync(url, null))).Keys);
        Assert.Contains("workspaceId", (await ErrorsAsync(await client.PostAsJsonAsync(url, new { workspaceId = Guid.NewGuid() }))).Keys);
    }

    [Fact]
    public async Task The_secret_pendency_is_resolved_only_once_the_secret_exists_in_the_vault()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var url = Resolve(automation.GetProperty("id").GetGuid(), PendencyId(automation, "Secret"));

        var refused = await client.PostAsync(url, null);
        await client.PostAsJsonAsync("/api/v1/secrets", new { name = "GITHUB_TOKEN", value = "segredo-nunca-devolvido" });
        var resolved = await client.PostAsync(url, null);

        Assert.Contains("GITHUB_TOKEN", (await ErrorsAsync(refused))["pendency"]);
        var body = await resolved.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);
        Assert.DoesNotContain("segredo-nunca-devolvido", body);
        using var json = JsonDocument.Parse(body);
        Assert.DoesNotContain(json.RootElement.GetProperty("pendencies").EnumerateArray(), p => p.GetProperty("kind").GetString() == "Secret");
    }

    [Fact]
    public async Task Unknown_pendency_automation_or_a_pendency_already_resolved_is_404()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var id = automation.GetProperty("id").GetGuid();
        await client.PostAsJsonAsync("/api/v1/secrets", new { name = "GITHUB_TOKEN", value = "x" });
        var secret = PendencyId(automation, "Secret");
        await client.PostAsync(Resolve(id, secret), null);

        await (await client.PostAsync(Resolve(id, secret), null)).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.Pendency.NotFound");
        await (await client.PostAsync(Resolve(id, Guid.NewGuid()), null)).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.Pendency.NotFound");
        await (await client.PostAsync(Resolve(Guid.NewGuid(), secret), null)).AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
    }

    [Fact]
    public async Task After_every_pendency_is_resolved_the_activation_goes_through()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var id = automation.GetProperty("id").GetGuid();
        var (workspaceId, _) = await _kit.CreateFolderWorkspaceAsync(client, "Meu Kerdos", repository: true);
        await client.PostAsJsonAsync("/api/v1/secrets", new { name = "GITHUB_TOKEN", value = "x" });

        await ReadAsync(await client.PostAsJsonAsync(Resolve(id, PendencyId(automation, "Workspace")), new { workspaceId }));
        var last = await ReadAsync(await client.PostAsync(Resolve(id, PendencyId(automation, "Secret")), null));
        var activated = await ReadAsync(await client.PostAsync($"{AutomationsUrl}/{id}/activate", null));

        Assert.Empty(last.GetProperty("pendencies").EnumerateArray());
        Assert.Empty(last.GetProperty("activationProblems").EnumerateArray());
        Assert.Equal("Active", activated.GetProperty("status").GetString());
        Assert.Equal(1, activated.GetProperty("currentVersion").GetInt32());
    }

    [Fact]
    public async Task Resolving_a_pendency_of_an_automation_already_activated_once_creates_a_version()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var id = automation.GetProperty("id").GetGuid();
        var (workspaceId, _) = await _kit.CreateFolderWorkspaceAsync(client, "Meu Kerdos", repository: true);
        await client.PostAsJsonAsync("/api/v1/secrets", new { name = "GITHUB_TOKEN", value = "x" });
        await client.PostAsJsonAsync(Resolve(id, PendencyId(automation, "Workspace")), new { workspaceId });
        await client.PostAsync(Resolve(id, PendencyId(automation, "Secret")), null);
        await client.PostAsync($"{AutomationsUrl}/{id}/activate", null);                                  // v1

        // Uma nova importação que substitui devolve pendências; resolvê-las depois de ativada alguma vez gera versão.
        await ReadAsync(await ConfirmAsync(client, Fixture("pacote-valido.noctua.json"), decisions:
            [new { kind = "Automation", name = Kerdos, action = "Replace" }, new { kind = "Automation", name = "Atualizar planilha", action = "Replace" }]));
        var replaced = await ReadAsync(await client.GetAsync($"{AutomationsUrl}/{id}"));
        Assert.Equal(2, replaced.GetProperty("currentVersion").GetInt32());

        var resolved = await ReadAsync(await client.PostAsJsonAsync(Resolve(id, PendencyId(replaced, "Workspace")), new { workspaceId }));

        Assert.Equal(3, resolved.GetProperty("currentVersion").GetInt32());
    }

    [Fact]
    public async Task Editing_the_step_directly_also_clears_a_workspace_pendency()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automation = await ImportedAsync(client);
        var id = automation.GetProperty("id").GetGuid();
        var (workspaceId, _) = await _kit.CreateFolderWorkspaceAsync(client, "Meu Kerdos", repository: true);
        var definition = JsonSerializer.Deserialize<Dictionary<string, object?>>(automation.GetProperty("definition").GetRawText())!;
        var steps = JsonSerializer.Deserialize<List<Dictionary<string, object?>>>(JsonSerializer.Serialize(definition["steps"]))!;
        steps[1]["workspaceId"] = workspaceId;
        definition["steps"] = steps;

        var updated = await ReadAsync(await client.PutAsJsonAsync($"{AutomationsUrl}/{id}", definition));

        Assert.DoesNotContain(updated.GetProperty("pendencies").EnumerateArray(), p => p.GetProperty("kind").GetString() == "Workspace");
    }

    // ---------- ida e volta (3.4)

    [Fact]
    public async Task Export_import_into_a_clean_instance_resolve_the_pendencies_and_activate()
    {
        // Instância A: automação completa, com espaço (repositório), segredo, perfil e quadro.
        using var source = _kit.NewInstance();
        using var clientA = await source.CreateAuthenticatedClientAsync();
        var (workspaceA, workspacePathA) = await _kit.CreateFolderWorkspaceAsync(clientA, "Kerdos", repository: true);
        var (boardA, columnsA) = await CreateBoardAsync(clientA, "Kerdos");
        var profileA = await ProfileIdAsync(clientA, "Profundo");
        await clientA.PostAsJsonAsync("/api/v1/secrets", new { name = "GITHUB_TOKEN", value = "token-da-instancia-a" });
        var created = await ReadAsync(await clientA.PostAsJsonAsync(AutomationsUrl, new
        {
            name = Kerdos,
            tags = new[] { "kerdos" },
            variables = new[] { new { name = "app", defaultValue = "Kerdos" } },
            modelProfileId = profileA,
            destination = new { kind = "Board", id = boardA },
            settings = new { entryColumns = new[] { new { state = "Failed", columnId = columnsA[2] } } },
            steps = new object[]
            {
                new { key = "pesquisa", name = "Pesquisa", instruction = "Pesquise sobre {app}.", actionType = "WebResearch", links = new[] { new { to = "implementar" } } },
                new
                {
                    key = "implementar", name = "Implementar", instruction = "Implemente usando {segredos.GITHUB_TOKEN}.", actionType = "Code",
                    workspaceId = workspaceA, contextFiles = new[] { Path.Combine(workspacePathA, "docs", "visao.md") }
                }
            },
            triggers = new object[] { new { schedule = new { type = "Manual" } }, new { schedule = new { type = "Cron", cronExpression = "0 9 * * 1" } } }
        }));
        Assert.Equal(HttpStatusCode.OK, (await clientA.PostAsync($"{AutomationsUrl}/{created.GetProperty("id").GetGuid()}/activate", null)).StatusCode);

        var exported = await ExportAsync(clientA, new { automationIds = new[] { created.GetProperty("id").GetGuid() }, includeDependencies = true });
        Assert.Equal(HttpStatusCode.OK, exported.StatusCode);
        var file = await exported.Content.ReadAsByteArrayAsync();

        // Instância B: limpa, outra pasta de dados, outro token.
        using var target = _kit.NewInstance();
        using var clientB = await target.CreateAuthenticatedClientAsync();
        Assert.Empty(await ItemsAsync(clientB, AutomationsUrl));

        var analysis = await ReadAsync(await AnalyzeAsync(clientB, file));
        Assert.Equal(HashOf(file), analysis.GetProperty("analysisHash").GetString());
        var summary = analysis.GetProperty("automations")[0];
        Assert.Equal(2, summary.GetProperty("pendencies").GetArrayLength());
        Assert.Equal("Profundo", analysis.GetProperty("modelProfiles")[0].GetProperty("name").GetString());       // "Profundo" já existe em B: conflito de perfil

        await ReadAsync(await ConfirmAsync(clientB, file, decisions: []));
        var imported = (await ItemsAsync(clientB, AutomationsUrl)).Single();
        var importedId = imported.GetProperty("id").GetGuid();
        Assert.Equal("Draft", imported.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await clientB.PostAsync($"{AutomationsUrl}/{importedId}/activate", null)).StatusCode);

        // Resolve o que a importação não podia trazer.
        var detail = await ReadAsync(await clientB.GetAsync($"{AutomationsUrl}/{importedId}"));
        var (workspaceB, _) = await _kit.CreateFolderWorkspaceAsync(clientB, "Kerdos local", repository: true);
        await clientB.PostAsJsonAsync("/api/v1/secrets", new { name = "GITHUB_TOKEN", value = "token-da-instancia-b" });
        await ReadAsync(await clientB.PostAsJsonAsync(Resolve(importedId, PendencyId(detail, "Workspace")), new { workspaceId = workspaceB }));
        await ReadAsync(await clientB.PostAsync(Resolve(importedId, PendencyId(detail, "Secret")), null));

        var activated = await ReadAsync(await clientB.PostAsync($"{AutomationsUrl}/{importedId}/activate", null));

        Assert.Equal("Active", activated.GetProperty("status").GetString());
        Assert.Equal(1, activated.GetProperty("currentVersion").GetInt32());
        var definition = activated.GetProperty("definition");
        Assert.Equal(["pesquisa", "implementar"], definition.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("key").GetString()!).ToArray());
        Assert.Equal("Implemente usando {segredos.GITHUB_TOKEN}.", definition.GetProperty("steps")[1].GetProperty("instruction").GetString());
        Assert.Equal("docs/visao.md", definition.GetProperty("steps")[1].GetProperty("contextFiles")[0].GetString());
        Assert.Equal(workspaceB, definition.GetProperty("steps")[1].GetProperty("workspaceId").GetGuid());
        Assert.Equal("Kerdos", (await ItemsAsync(clientB, "/api/v1/boards")).Single().GetProperty("name").GetString());
        Assert.Equal(["Manual", "Cron"], definition.GetProperty("triggers").EnumerateArray().Select(t => t.GetProperty("schedule").GetProperty("type").GetString()!).ToArray());
        Assert.Equal("0 9 * * 1", definition.GetProperty("triggers")[1].GetProperty("schedule").GetProperty("cronExpression").GetString());

        // O valor do segredo da instância A nunca viajou.
        Assert.DoesNotContain("token-da-instancia-a", System.Text.Encoding.UTF8.GetString(file));
    }
}
