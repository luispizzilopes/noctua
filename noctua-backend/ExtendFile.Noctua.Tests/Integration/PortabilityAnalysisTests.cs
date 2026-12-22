using System.Net;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Fase 1 da importação (RN-A14, RN-A16): análise sem efeitos colaterais.</summary>
public class PortabilityAnalysisTests : IDisposable
{
    private readonly PortabilityTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private static async Task<(int Automations, int Profiles, int Boards)> CountsAsync(HttpClient client)
        => ((await ItemsAsync(client, "/api/v1/automations")).Length,
            (await ItemsAsync(client, "/api/v1/model-profiles")).Length,
            (await ItemsAsync(client, "/api/v1/boards")).Length);

    [Fact]
    public async Task A_valid_file_is_summarized_completely_and_nothing_is_written()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var content = Fixture("pacote-valido.noctua.json");
        var before = await CountsAsync(client);

        var analysis = await ReadAsync(await AnalyzeAsync(client, content));

        Assert.Equal(1, analysis.GetProperty("formatVersion").GetInt32());
        Assert.Equal("Ana", analysis.GetProperty("author").GetString());
        Assert.Equal("0.1.0", analysis.GetProperty("noctuaVersion").GetString());
        Assert.Equal(HashOf(content), analysis.GetProperty("analysisHash").GetString());
        Assert.Equal(before, await CountsAsync(client));               // nada foi gravado
        Assert.Equal(3, before.Profiles);                              // só os perfis iniciais
        Assert.Equal(0, before.Automations);
        Assert.Equal(0, before.Boards);
        Assert.Equal(["Novas features do Kerdos", "Atualizar planilha"],
            analysis.GetProperty("automations").EnumerateArray().Select(a => a.GetProperty("name").GetString()!).ToArray());
        Assert.Equal("Pesquisador", analysis.GetProperty("modelProfiles")[0].GetProperty("name").GetString());
        Assert.Equal("Kerdos", analysis.GetProperty("boards")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_summary_shows_instructions_permissions_commands_sites_and_integrations_in_full()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var analysis = await ReadAsync(await AnalyzeAsync(client, Fixture("pacote-valido.noctua.json")));

        var kerdos = analysis.GetProperty("automations")[0];
        var steps = kerdos.GetProperty("steps").EnumerateArray().ToArray();
        Assert.Equal("Pesquise melhorias para {app}.", steps[0].GetProperty("instruction").GetString());
        Assert.Contains("{segredos.GITHUB_TOKEN}", steps[1].GetProperty("instruction").GetString());
        Assert.True(steps[1].GetProperty("permissions").GetProperty("pushCode").GetBoolean());
        Assert.True(steps[1].GetProperty("permissions").GetProperty("writeFiles").GetBoolean());
        Assert.Equal(["git", "gh", "dotnet test"], kerdos.GetProperty("allowedCommands").EnumerateArray().Select(c => c.GetString()!).ToArray());
        Assert.Equal(["github.com", "news.ycombinator.com"], kerdos.GetProperty("allowedSites").EnumerateArray().Select(c => c.GetString()!).ToArray());
        Assert.Equal("Pesquisador", steps[0].GetProperty("modelProfile").GetString() ?? "Pesquisador");
        Assert.Equal("Kerdos", steps[1].GetProperty("workspace").GetString());
        Assert.Equal(["Manual", "FixedTimes"], kerdos.GetProperty("triggers").EnumerateArray().Select(t => t.GetProperty("type").GetString()!).ToArray());
        Assert.Contains("08:00", kerdos.GetProperty("triggers")[1].GetProperty("description").GetString());
    }

    [Fact]
    public async Task Unrestricted_steps_and_mcp_integrations_are_highlighted()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var analysis = await ReadAsync(await AnalyzeAsync(client, Fixture("pacote-valido.noctua.json")));

        var sheet = analysis.GetProperty("automations")[1];
        Assert.Equal(["Atualizar tudo"], sheet.GetProperty("unrestrictedSteps").EnumerateArray().Select(s => s.GetString()!).ToArray());
        Assert.True(sheet.GetProperty("steps")[0].GetProperty("unrestricted").GetBoolean());
        Assert.Equal(["Google Sheets"], sheet.GetProperty("mcpServers").EnumerateArray().Select(s => s.GetString()!).ToArray());
        Assert.Contains(analysis.GetProperty("automations")[1].GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("sem restrições"));
        Assert.Empty(analysis.GetProperty("automations")[0].GetProperty("unrestrictedSteps").EnumerateArray());
    }

    [Fact]
    public async Task Pendencies_and_warnings_are_listed()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var analysis = await ReadAsync(await AnalyzeAsync(client, Fixture("pacote-valido.noctua.json")));

        var kerdos = analysis.GetProperty("automations")[0];
        var pendencies = kerdos.GetProperty("pendencies").EnumerateArray().ToArray();
        var workspace = Assert.Single(pendencies, p => p.GetProperty("kind").GetString() == "Workspace");
        Assert.Equal("Kerdos", workspace.GetProperty("key").GetString());
        Assert.Equal("Repository", workspace.GetProperty("expects").GetString());
        Assert.Equal("GITHUB_TOKEN", Assert.Single(pendencies, p => p.GetProperty("kind").GetString() == "Secret").GetProperty("key").GetString());
        var warnings = kerdos.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).ToArray();
        Assert.Contains(warnings, w => w.Contains("/Users/ana/projetos/kerdos/docs") && w.Contains("não é reescrito"));
        Assert.Contains(warnings, w => w.Contains("Coluna que não existe"));
    }

    [Fact]
    public async Task Name_conflicts_are_reported_with_the_choices_each_kind_accepts()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await client.PostAsync(AnalyzeUrl, null);
        await ReadAsync(await client.PostAsync(AutomationsUrl, JsonContentOf(new { name = "novas features do kerdos" })));
        await CreateBoardAsync(client, "Kerdos");
        await ReadAsync(await client.PostAsync("/api/v1/model-profiles", JsonContentOf(new { name = "Pesquisador", model = "haiku" })));

        var analysis = await ReadAsync(await AnalyzeAsync(client, Fixture("pacote-valido.noctua.json")));

        var automation = analysis.GetProperty("automations")[0].GetProperty("conflict");
        Assert.Equal("novas features do kerdos", automation.GetProperty("existingName").GetString());
        Assert.Equal(["Copy", "Replace"], automation.GetProperty("actions").EnumerateArray().Select(a => a.GetString()!).ToArray());
        Assert.Equal(["UseExisting", "Copy", "Replace"], analysis.GetProperty("modelProfiles")[0].GetProperty("conflict").GetProperty("actions").EnumerateArray().Select(a => a.GetString()!).ToArray());
        Assert.Equal(["UseExisting", "Copy"], analysis.GetProperty("boards")[0].GetProperty("conflict").GetProperty("actions").EnumerateArray().Select(a => a.GetString()!).ToArray());
        Assert.Equal(JsonValueKind.Null, analysis.GetProperty("automations")[1].TryGetProperty("conflict", out var none) ? none.ValueKind : JsonValueKind.Null);
    }

    private static StringContent JsonContentOf(object value)
        => new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    // ---------- recusas

    [Fact]
    public async Task A_file_with_a_newer_format_version_is_refused_asking_to_update()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var errors = await ErrorsAsync(await AnalyzeAsync(client, Fixture("pacote-versao-3.noctua.json")));

        var message = errors["formatVersion"];
        Assert.Contains("versão 3", message);
        Assert.Contains("Atualize o Noctua", message);
        Assert.Equal((0, 3, 0), await CountsAsync(client));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Versions_older_than_the_supported_minimum_are_refused(int version)
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var content = Encoding.UTF8.GetBytes($"{{\"formatVersion\":{version},\"automations\":[{{\"name\":\"x\",\"definition\":{{}}}}]}}");

        Assert.Contains("formatVersion", (await ErrorsAsync(await AnalyzeAsync(client, content))).Keys);
    }

    [Fact]
    public async Task A_file_without_a_format_version_is_refused()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var errors = await ErrorsAsync(await AnalyzeAsync(client, Encoding.UTF8.GetBytes("{\"automations\":[]}")));

        Assert.Contains("formatVersion", errors.Keys);
    }

    [Fact]
    public async Task A_malformed_file_is_refused_with_a_clear_message()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var errors = await ErrorsAsync(await AnalyzeAsync(client, Fixture("pacote-malformado.noctua.json")));

        Assert.Contains("JSON válido", errors["file"]);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"texto\"")]
    [InlineData("{\"formatVersion\":1,\"automations\":\"não é lista\"}")]
    [InlineData("{\"formatVersion\":1}")]
    public async Task Files_with_the_wrong_shape_or_nothing_to_import_are_refused(string json)
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        await ErrorsAsync(await AnalyzeAsync(client, Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public async Task Missing_or_empty_file_is_400_and_a_file_above_the_size_limit_is_refused()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var none = await client.PostAsync(AnalyzeUrl, new MultipartFormDataContent());
        var empty = await AnalyzeAsync(client, []);
        var huge = await AnalyzeAsync(client, Encoding.UTF8.GetBytes("{\"formatVersion\":1,\"x\":\"" + new string('a', 5 * 1024 * 1024) + "\"}"));

        Assert.Equal(HttpStatusCode.BadRequest, none.StatusCode);                   // sem partes: recusado pelo próprio MVC
        Assert.Contains("file", (await ErrorsAsync(empty)).Keys);
        Assert.Contains("tamanho máximo", (await ErrorsAsync(huge))["file"]);
    }

    [Fact]
    public async Task A_file_with_a_loop_is_refused_citing_the_steps_and_the_path()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var errors = await ErrorsAsync(await AnalyzeAsync(client, Fixture("pacote-com-laco.noctua.json")));

        var loop = errors.Single(e => e.Value.Contains("laço"));
        Assert.StartsWith("automations[0].definition.steps[", loop.Key);
        Assert.Contains("Pesquisa → Plano → Pesquisa", loop.Value);
        Assert.Equal((0, 3, 0), await CountsAsync(client));
    }

    [Fact]
    public async Task An_invalid_file_lists_every_problem_with_its_path()
    {
        using var factory = _kit.NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var errors = await ErrorsAsync(await AnalyzeAsync(client, Fixture("pacote-invalido.noctua.json")));

        Assert.Contains("automations[0].definition.steps[0].contextFiles[0]", errors.Keys);
        Assert.Contains("automations[0].definition.steps[1].maxRetries", errors.Keys);
        Assert.Contains("automations[0].definition.triggers[0].schedule.cronExpression", errors.Keys);
        Assert.Contains("automations[0].definition.triggers[1].schedule.everyMinutes", errors.Keys);
        Assert.Contains("automations[1].name", errors.Keys);
        Assert.Contains(errors.Keys, k => k.StartsWith("modelProfiles[0]"));
        Assert.Contains(errors.Keys, k => k.StartsWith("boards[0]"));
        Assert.Equal((0, 3, 0), await CountsAsync(client));
    }

    [Fact]
    public async Task Analysis_requires_the_access_token()
    {
        using var factory = _kit.NewInstance();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await AnalyzeAsync(anonymous, Fixture("pacote-valido.noctua.json"))).StatusCode);
    }
}
