using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;

namespace ExtendFile.Noctua.Tests.Integration;

public class PortabilityExportTests : IDisposable
{
    private const string ExportUrl = "/api/v1/portability/export";
    private const string Secret = "valor-secreto-que-nao-pode-vazar-123";

    private readonly PortabilityTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private static readonly Regex Guid = new(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

    /// <summary>Automação completa: espaço (repositório), segredo, perfil, quadro com coluna de entrada, arquivo de contexto absoluto.</summary>
    private async Task<(Guid AutomationId, string WorkspacePath)> SeedAsync(HttpClient client, string name = "Novas features do Kerdos")
    {
        var (workspaceId, workspacePath) = await _kit.CreateFolderWorkspaceAsync(client, "Kerdos", repository: true);
        var (boardId, columns) = await CreateBoardAsync(client, "Kerdos");
        var profileId = await ProfileIdAsync(client, "Profundo");
        await client.PostAsJsonAsync("/api/v1/secrets", new { name = "GITHUB_TOKEN", value = Secret });

        var created = await ReadAsync(await client.PostAsJsonAsync(PortabilityTestKit.AutomationsUrl, new
        {
            name,
            description = "Pesquisa e implementa",
            tags = new[] { "kerdos" },
            variables = new object[]
            {
                new { name = "app", defaultValue = "Kerdos", description = "Nome do app" },
                new { name = "repo", defaultValue = workspacePath, description = "Caminho do repositório" }
            },
            modelProfileId = profileId,
            destination = new { kind = "Board", id = boardId },
            settings = new { entryColumns = new[] { new { state = "Failed", columnId = columns[2] } } },
            steps = new object[]
            {
                new
                {
                    key = "pesquisa", name = "Pesquisa", instruction = "Pesquise sobre {app}.", actionType = "WebResearch",
                    links = new[] { new { to = "implementar" } }
                },
                new
                {
                    key = "implementar", name = "Implementar", instruction = "Implemente usando {segredos.GITHUB_TOKEN} em {repo}.",
                    actionType = "Code", workspaceId, modelProfileId = profileId,
                    contextFiles = new[] { Path.Combine(workspacePath, "docs", "visao.md") }
                }
            },
            triggers = new object[]
            {
                new { schedule = new { type = "Manual" } },
                new { schedule = new { type = "Cron", cronExpression = "0 9 * * 1" } }
            }
        }));
        return (created.GetProperty("id").GetGuid(), workspacePath);
    }

    private static async Task<(JsonElement Root, string Text, HttpResponseMessage Response)> ExportOkAsync(HttpClient client, object body)
    {
        var response = await ExportAsync(client, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(text);
        return (json.RootElement.Clone(), text, response);
    }

    [Fact]
    public async Task Export_is_a_download_named_after_the_automation_with_the_format_header_fields()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await client.PutAsJsonAsync("/api/v1/settings", SettingsApiTests.ValidSettings());
        var (id, _) = await SeedAsync(client);

        var (root, _, response) = await ExportOkAsync(client, new { automationIds = new[] { id } });

        Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal("novas-features-do-kerdos.noctua.json", response.Content.Headers.ContentDisposition.FileName?.Trim('"') ?? response.Content.Headers.ContentDisposition.FileNameStar);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(5, root.GetProperty("formatVersion").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("noctuaVersion").GetString()));
        Assert.Equal(DateTimeKind.Utc, root.GetProperty("exportedAt").GetDateTime().Kind);
        Assert.Equal(1, root.GetProperty("automations").GetArrayLength());
    }

    [Fact]
    public async Task Author_comes_from_the_instance_settings()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var settings = JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(SettingsApiTests.ValidSettings()))!;
        settings["authorName"] = "Luis Felipe";
        await client.PutAsJsonAsync("/api/v1/settings", settings);
        var (id, _) = await SeedAsync(client);

        var (root, _, _) = await ExportOkAsync(client, new { automationIds = new[] { id } });

        Assert.Equal("Luis Felipe", root.GetProperty("author").GetString());
    }

    [Fact]
    public async Task The_file_has_no_absolute_paths_no_secret_values_and_no_identifiers()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (id, workspacePath) = await SeedAsync(client);

        var (_, text, _) = await ExportOkAsync(client, new { automationIds = new[] { id }, includeDependencies = true });

        Assert.DoesNotContain(workspacePath, text);
        Assert.DoesNotContain(_kit.Temp.Path, text);
        Assert.DoesNotContain(Secret, text);
        Assert.DoesNotContain("nct_", text);
        Assert.DoesNotMatch(Guid, text);
        Assert.DoesNotContain("\"id\"", text);
    }

    [Fact]
    public async Task Workspace_and_secret_become_named_pendencies_without_path_or_value()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (id, _) = await SeedAsync(client);

        var (root, _, _) = await ExportOkAsync(client, new { automationIds = new[] { id } });

        var automation = root.GetProperty("automations")[0];
        var pendencies = automation.GetProperty("pendencies").EnumerateArray().ToArray();
        var workspace = Assert.Single(pendencies, p => p.GetProperty("kind").GetString() == "Workspace");
        var secret = Assert.Single(pendencies, p => p.GetProperty("kind").GetString() == "Secret");
        Assert.Equal("Kerdos", workspace.GetProperty("key").GetString());
        Assert.Equal("Repository", workspace.GetProperty("expects").GetString());
        Assert.Equal(["implementar"], workspace.GetProperty("steps").EnumerateArray().Select(s => s.GetString()!).ToArray());
        Assert.Equal("GITHUB_TOKEN", secret.GetProperty("key").GetString());
        var step = automation.GetProperty("definition").GetProperty("steps")[1];
        Assert.Equal("Kerdos", step.GetProperty("workspace").GetString());
        Assert.False(step.TryGetProperty("workspaceId", out _));
    }

    [Fact]
    public async Task References_become_names_and_context_files_become_relative()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (id, _) = await SeedAsync(client);

        var (root, _, _) = await ExportOkAsync(client, new { automationIds = new[] { id } });

        var definition = root.GetProperty("automations")[0].GetProperty("definition");
        Assert.Equal("Profundo", definition.GetProperty("modelProfile").GetString());
        Assert.Equal("Board", definition.GetProperty("destination").GetProperty("kind").GetString());
        Assert.Equal("Kerdos", definition.GetProperty("destination").GetProperty("name").GetString());
        var entry = definition.GetProperty("settings").GetProperty("entryColumns")[0];
        Assert.Equal("Failed", entry.GetProperty("state").GetString());
        Assert.Equal("Problemas", entry.GetProperty("column").GetString());
        var step = definition.GetProperty("steps")[1];
        Assert.Equal("Profundo", step.GetProperty("modelProfile").GetString());
        Assert.Equal("docs/visao.md", step.GetProperty("contextFiles")[0].GetString());
    }

    [Fact]
    public async Task A_variable_default_that_is_an_absolute_path_is_left_out()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (id, _) = await SeedAsync(client);

        var (root, _, _) = await ExportOkAsync(client, new { automationIds = new[] { id } });

        var variables = root.GetProperty("automations")[0].GetProperty("definition").GetProperty("variables").EnumerateArray().ToArray();
        Assert.Equal("Kerdos", variables.Single(v => v.GetProperty("name").GetString() == "app").GetProperty("defaultValue").GetString());
        Assert.False(variables.Single(v => v.GetProperty("name").GetString() == "repo").TryGetProperty("defaultValue", out _));
    }

    [Fact]
    public async Task Dependencies_come_with_the_option_and_only_then()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (id, _) = await SeedAsync(client);

        var (alone, _, _) = await ExportOkAsync(client, new { automationIds = new[] { id } });
        var (withDependencies, _, _) = await ExportOkAsync(client, new { automationIds = new[] { id }, includeDependencies = true });

        Assert.False(alone.TryGetProperty("modelProfiles", out _) && alone.GetProperty("modelProfiles").GetArrayLength() > 0);
        Assert.False(alone.TryGetProperty("boards", out _) && alone.GetProperty("boards").GetArrayLength() > 0);
        var profile = Assert.Single(withDependencies.GetProperty("modelProfiles").EnumerateArray());
        Assert.Equal("Profundo", profile.GetProperty("name").GetString());
        Assert.Equal("opus", profile.GetProperty("model").GetString());
        Assert.Equal("sonnet", profile.GetProperty("fallbackModel").GetString());
        var board = Assert.Single(withDependencies.GetProperty("boards").EnumerateArray());
        Assert.Equal("Kerdos", board.GetProperty("name").GetString());
        Assert.Equal(["A fazer", "Para revisar", "Problemas", "Concluído"], board.GetProperty("columns").EnumerateArray().Select(c => c.GetString()!).ToArray());
    }

    [Fact]
    public async Task Package_with_profiles_and_boards_only_and_without_cards_gets_a_generic_name()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (boardId, columns) = await CreateBoardAsync(client, "Pessoal");
        await client.PostAsJsonAsync($"/api/v1/boards/{boardId}/cards", new { columnId = columns[0], title = "Cartão que não pode ir" });
        var profileId = await ProfileIdAsync(client, "Rápido");

        var (root, text, response) = await ExportOkAsync(client, new { modelProfileIds = new[] { profileId }, boardIds = new[] { boardId } });

        Assert.StartsWith("noctua-pacote-", response.Content.Headers.ContentDisposition!.FileName?.Trim('"') ?? response.Content.Headers.ContentDisposition.FileNameStar);
        Assert.DoesNotContain("Cartão que não pode ir", text);
        Assert.Equal(0, root.GetProperty("automations").GetArrayLength());
        Assert.Equal("Rápido", root.GetProperty("modelProfiles")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Chained_trigger_exports_the_source_by_name_and_skips_a_source_that_is_gone()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var source = await ReadAsync(await client.PostAsJsonAsync(PortabilityTestKit.AutomationsUrl, new { name = "Pesquisa" }));
        var chained = await ReadAsync(await client.PostAsJsonAsync(PortabilityTestKit.AutomationsUrl, new
        {
            name = "Depois",
            triggers = new[] { new { schedule = new { type = "Chained", sourceAutomationId = source.GetProperty("id").GetGuid() } } }
        }));

        var (root, text, _) = await ExportOkAsync(client, new { automationIds = new[] { chained.GetProperty("id").GetGuid() } });

        var trigger = root.GetProperty("automations")[0].GetProperty("definition").GetProperty("triggers")[0];
        Assert.Equal("Pesquisa", trigger.GetProperty("sourceAutomation").GetString());
        Assert.False(trigger.GetProperty("schedule").TryGetProperty("sourceAutomationId", out _));
        Assert.DoesNotMatch(Guid, text);

        var deleted = new HttpRequestMessage(HttpMethod.Delete, $"{PortabilityTestKit.AutomationsUrl}/{source.GetProperty("id").GetGuid()}")
        { Content = JsonContent.Create(new { confirm = true, keepHistory = false }) };
        await client.SendAsync(deleted);
        var (afterDelete, _, _) = await ExportOkAsync(client, new { automationIds = new[] { chained.GetProperty("id").GetGuid() } });
        Assert.Equal(0, afterDelete.GetProperty("automations")[0].GetProperty("definition").GetProperty("triggers").GetArrayLength());
    }

    [Fact]
    public async Task Unrestricted_steps_are_exported_flagged_and_the_confirmation_is_not()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var created = await ReadAsync(await client.PostAsJsonAsync(PortabilityTestKit.AutomationsUrl, new
        {
            name = "Perigosa",
            steps = new[] { new { key = "a", name = "Aplicar tudo", instruction = "x", actionType = "Free", unrestricted = true, unrestrictedConfirmation = new { confirmed = true, stepName = "Aplicar tudo" } } }
        }));

        var (root, text, _) = await ExportOkAsync(client, new { automationIds = new[] { created.GetProperty("id").GetGuid() } });

        Assert.True(root.GetProperty("automations")[0].GetProperty("definition").GetProperty("steps")[0].GetProperty("unrestricted").GetBoolean());
        Assert.DoesNotContain("unrestrictedConfirmation", text);
    }

    [Fact]
    public async Task Empty_selection_is_400_and_unknown_items_are_404()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var empty = await ExportAsync(client, new { });
        var unknownAutomation = await ExportAsync(client, new { automationIds = new[] { System.Guid.NewGuid() } });
        var unknownProfile = await ExportAsync(client, new { modelProfileIds = new[] { System.Guid.NewGuid() } });
        var unknownBoard = await ExportAsync(client, new { boardIds = new[] { System.Guid.NewGuid() } });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        await unknownAutomation.AssertProblemAsync(HttpStatusCode.NotFound, "Automation.NotFound");
        await unknownProfile.AssertProblemAsync(HttpStatusCode.NotFound, "ModelProfile.NotFound");
        await unknownBoard.AssertProblemAsync(HttpStatusCode.NotFound, "Board.NotFound");
    }

    [Fact]
    public async Task Export_requires_the_access_token()
    {
        using var factory = _kit.NewInstance();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await ExportAsync(anonymous, new { automationIds = new[] { System.Guid.NewGuid() } })).StatusCode);
    }
}
