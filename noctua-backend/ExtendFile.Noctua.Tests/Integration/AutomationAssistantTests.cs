using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Assistente de automações (RN-I01 a RN-I09), sempre com o CLI falso: nunca o Claude real.</summary>
public class AutomationAssistantTests : IDisposable
{
    private const string Base = "/api/v1/automation-assistant";
    private const string AutomationsUrl = "/api/v1/automations";
    private const string WorkspacesUrl = "/api/v1/workspaces";

    private readonly TempDirectory _temp = new();
    private readonly List<IDisposable> _disposables = [];

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        _temp.Dispose();
    }

    private (NoctuaWebApplicationFactory Factory, FakeClaude? Fake) NewInstance(params string[] fixtures)
    {
        var fake = fixtures.Length == 0 ? null : FakeClaude.Create(_temp, new FakeClaudeOptions { Fixtures = fixtures });
        var factory = new NoctuaWebApplicationFactory
        {
            ConfigureServices = fake is null ? null : services => services.AddSingleton(ClaudeTestKit.Settings(fake.ScriptPath, _ => null))
        };
        _disposables.Add(factory);
        return (factory, fake);
    }

    private string NewFolder(string name = "Downloads")
    {
        var folder = _temp.Combine(name);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static object[] Say(string text) => [new { role = "User", content = text }];

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, object[] messages, object[]? paths = null)
        => client.PostAsJsonAsync($"{Base}/messages", new { messages, paths = paths ?? [] });

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.Clone();
    }

    /// <summary>Erros de validação saem como 400 com code "Validation" e o código específico na chave de <c>errors</c>.</summary>
    private static async Task AssertValidationAsync(HttpResponseMessage response, string code)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(code, out _), $"errors não tem {code}: {json.RootElement.GetRawText()}");
    }

    // ---------- conversa

    [Fact]
    public async Task A_question_asks_for_the_path_and_runs_claude_without_tools_in_an_empty_folder()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, fake) = NewInstance("assistente-pergunta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var reply = await ReadAsync(await SendAsync(client, Say("corrigir bugs no meu repositório do archdraw")));

        Assert.Equal("question", reply.GetProperty("kind").GetString());
        var need = reply.GetProperty("needs")[0];
        Assert.Equal("archdraw-backend", need.GetProperty("key").GetString());
        Assert.Equal("Repository", need.GetProperty("expects").GetString());
        Assert.Equal(JsonValueKind.Null, reply.GetProperty("proposal").ValueKind);

        // RN-I05: nenhuma ferramenta liberada, todas negadas, uma única volta, sem tocar na pasta do usuário.
        var args = fake!.Arguments;
        Assert.DoesNotContain("--allowedTools", args);
        var denied = args.SkipWhile(a => a != "--disallowedTools").Skip(1).TakeWhile(a => !a.StartsWith("--")).ToList();
        Assert.Contains("Bash", denied);
        Assert.Contains("Write", denied);
        Assert.Contains("WebFetch", denied);
        Assert.Equal("1", args[args.ToList().IndexOf("--max-turns") + 1]);
        Assert.StartsWith("--append-system-prompt=", args.Single(a => a.StartsWith("--append-system-prompt")));
        Assert.Contains("<usuario>corrigir bugs no meu repositório do archdraw</usuario>", fake.StandardInput);
        Assert.DoesNotContain(_temp.Path + "/Downloads", fake.WorkingDirectory);
    }

    [Fact]
    public async Task Without_claude_the_conversation_is_refused_with_409()
    {
        var (factory, _) = NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await SendAsync(client, Say("oi"));

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Assistant.ClaudeUnavailable");
    }

    [Fact]
    public async Task The_conversation_has_limits_and_must_end_with_a_user_message()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, fake) = NewInstance("assistente-pergunta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var tooMany = Enumerable.Range(0, 25).Select(i => (object)new { role = i % 2 == 0 ? "User" : "Assistant", content = "x" }).ToArray();
        await AssertValidationAsync(await SendAsync(client, tooMany), "Assistant.ConversationTooLong");

        var tooBig = new object[] { new { role = "User", content = new string('a', 20_001) } };
        await AssertValidationAsync(await SendAsync(client, tooBig), "Assistant.ConversationTooLong");

        var endsWithAssistant = new object[] { new { role = "User", content = "oi" }, new { role = "Assistant", content = "olá" } };
        await AssertValidationAsync(await SendAsync(client, endsWithAssistant), "Assistant.LastMessageNotUser");

        Assert.Equal(0, fake!.CallCount);
    }

    [Fact]
    public async Task A_valid_proposal_comes_with_the_review_summary_and_the_validated_path_facts()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, fake) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = NewFolder();
        File.WriteAllText(Path.Combine(folder, "README.md"), "x");

        var reply = await ReadAsync(await SendAsync(client, Say("relatório a cada hora em Downloads"), [new { key = "downloads", path = folder }]));

        Assert.Equal("proposal", reply.GetProperty("kind").GetString());
        var proposal = reply.GetProperty("proposal");
        Assert.False(proposal.GetProperty("opensPullRequests").GetBoolean());
        var analysis = proposal.GetProperty("analysis");
        var automation = analysis.GetProperty("automations")[0];
        Assert.Equal("Relatório do assistente", automation.GetProperty("name").GetString());
        Assert.Equal("downloads", automation.GetProperty("pendencies")[0].GetProperty("key").GetString());
        Assert.False(string.IsNullOrWhiteSpace(analysis.GetProperty("analysisHash").GetString()));
        Assert.Contains("formatVersion", proposal.GetProperty("fileContent").GetString());

        // Os fatos do caminho (não o conteúdo) chegaram ao Claude.
        Assert.Contains("downloads: pasta (não é repositório git)", fake!.StandardInput);
        Assert.Contains("README.md", fake.StandardInput);
        Assert.Empty(await ItemsAsync(client, AutomationsUrl)); // nada foi criado ainda (RN-I01)
    }

    [Fact]
    public async Task A_refused_proposal_is_sent_back_to_claude_to_be_fixed()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, fake) = NewInstance("assistente-proposta-irrestrita.jsonl", "assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = NewFolder();

        var reply = await ReadAsync(await SendAsync(client, Say("relatório"), [new { key = "downloads", path = folder }]));

        Assert.Equal("proposal", reply.GetProperty("kind").GetString());
        Assert.Equal(2, fake!.CallCount);
        var correction = fake.StandardInputOf(2);
        Assert.Contains("<correcao>", correction);
        Assert.Contains("sem restrições", correction);
    }

    [Theory]
    [InlineData("assistente-proposta-irrestrita.jsonl")]
    [InlineData("assistente-proposta-push.jsonl")]
    [InlineData("assistente-proposta-segredo.jsonl")]
    [InlineData("assistente-proposta-caminho.jsonl")]
    [InlineData("assistente-proposta-sem-caminho.jsonl")]
    [InlineData("assistente-malformada.jsonl")]
    public async Task A_proposal_that_keeps_being_refused_ends_in_502_after_the_corrections(string fixture)
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, fake) = NewInstance(fixture);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await SendAsync(client, Say("relatório"), [new { key = "downloads", path = NewFolder() }]);

        await response.AssertProblemAsync(HttpStatusCode.BadGateway, "Assistant.NoUsableReply");
        Assert.Equal(3, fake!.CallCount); // 1 + 2 correções
    }

    // ---------- caminhos

    [Fact]
    public async Task Path_validation_returns_only_facts_and_refuses_missing_sensitive_and_wrong_kind()
    {
        var (factory, _) = NewInstance();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = NewFolder("projeto");
        File.WriteAllText(Path.Combine(folder, "package.json"), "{}");
        File.WriteAllText(Path.Combine(folder, "segredo.txt"), "nao deve aparecer");

        var facts = await ReadAsync(await client.PostAsJsonAsync($"{Base}/paths/validate", new { key = "projeto", path = folder }));
        Assert.Equal("Folder", facts.GetProperty("kind").GetString());
        Assert.Equal("projeto", facts.GetProperty("name").GetString());
        Assert.Equal(["package.json"], facts.GetProperty("projectFiles").EnumerateArray().Select(f => f.GetString()!).ToArray());
        Assert.DoesNotContain("segredo.txt", facts.GetRawText());

        var missing = await client.PostAsJsonAsync($"{Base}/paths/validate", new { key = "x", path = _temp.Combine("nao-existe") });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var home = await client.PostAsJsonAsync($"{Base}/paths/validate", new { key = "x", path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) });
        Assert.Equal(HttpStatusCode.BadRequest, home.StatusCode);

        var notRepository = await client.PostAsJsonAsync($"{Base}/paths/validate", new { key = "x", path = folder, expects = "Repository" });
        await AssertValidationAsync(notRepository, "Assistant.NotARepository");
    }

    // ---------- criação

    private static async Task<JsonElement[]> ItemsAsync(HttpClient client, string url)
    {
        var page = await ReadAsync(await client.GetAsync(url));
        return page.GetProperty("items").EnumerateArray().Select(i => i.Clone()).ToArray();
    }

    private async Task<(JsonElement Proposal, string Folder)> ProposeAsync(HttpClient client)
    {
        var folder = NewFolder();
        var reply = await ReadAsync(await SendAsync(client, Say("relatório"), [new { key = "downloads", path = folder }]));
        return (reply.GetProperty("proposal"), folder);
    }

    private static object CreateBody(JsonElement proposal, string folder, string? newName = null) => new
    {
        fileContent = proposal.GetProperty("fileContent").GetString(),
        analysisHash = proposal.GetProperty("analysis").GetProperty("analysisHash").GetString(),
        paths = new[] { new { key = "downloads", path = folder } },
        opensPullRequests = proposal.GetProperty("opensPullRequests").GetBoolean(),
        newName
    };

    [Fact]
    public async Task Confirming_creates_a_draft_registers_the_workspace_and_resolves_the_pendency_without_activating()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (proposal, folder) = await ProposeAsync(client);

        var automation = await ReadAsync(await client.PostAsJsonAsync($"{Base}/create", CreateBody(proposal, folder)));

        Assert.Equal("Draft", automation.GetProperty("status").GetString());
        Assert.Empty(automation.GetProperty("pendencies").EnumerateArray());
        var workspace = Assert.Single(await ItemsAsync(client, WorkspacesUrl));
        Assert.Equal("downloads", workspace.GetProperty("name").GetString());
        // O caminho é guardado resolvido (no macOS /var vira /private/var), então compara o destino, não o texto.
        var stored = workspace.GetProperty("path").GetString()!;
        Assert.True(Directory.Exists(stored));
        Assert.Equal(new DirectoryInfo(folder).Name, new DirectoryInfo(stored).Name);
        var step = automation.GetProperty("definition").GetProperty("steps")[0];
        Assert.Equal(workspace.GetProperty("id").GetGuid(), step.GetProperty("workspaceId").GetGuid());
    }

    [Fact]
    public async Task Confirming_reuses_the_workspace_already_registered_for_that_path()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (proposal, folder) = await ProposeAsync(client);
        var existing = await ReadAsync(await client.PostAsJsonAsync(WorkspacesUrl, new { name = "Minha pasta", path = folder }));

        var automation = await ReadAsync(await client.PostAsJsonAsync($"{Base}/create", CreateBody(proposal, folder)));

        Assert.Single(await ItemsAsync(client, WorkspacesUrl));
        Assert.Equal(existing.GetProperty("id").GetGuid(), automation.GetProperty("definition").GetProperty("steps")[0].GetProperty("workspaceId").GetGuid());
    }

    [Fact]
    public async Task An_existing_name_asks_for_a_new_one_and_never_replaces()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (proposal, folder) = await ProposeAsync(client);
        (await client.PostAsJsonAsync($"{Base}/create", CreateBody(proposal, folder))).EnsureSuccessStatusCode();

        var conflict = await client.PostAsJsonAsync($"{Base}/create", CreateBody(proposal, folder));
        await conflict.AssertProblemAsync(HttpStatusCode.Conflict, "Assistant.NameInUse");

        var copy = await ReadAsync(await client.PostAsJsonAsync($"{Base}/create", CreateBody(proposal, folder, newName: "Relatório 2")));
        Assert.Equal("Relatório 2", copy.GetProperty("definition").GetProperty("name").GetString());
        Assert.Equal(2, (await ItemsAsync(client, AutomationsUrl)).Length);
        Assert.Single(await ItemsAsync(client, WorkspacesUrl));
    }

    [Fact]
    public async Task A_path_that_disappeared_or_is_missing_refuses_the_creation_and_creates_nothing()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (proposal, folder) = await ProposeAsync(client);

        Directory.Delete(folder);
        var gone = await client.PostAsJsonAsync($"{Base}/create", CreateBody(proposal, folder));
        await AssertValidationAsync(gone, "Assistant.PathNotUsable");

        var noPaths = await client.PostAsJsonAsync($"{Base}/create", new
        {
            fileContent = proposal.GetProperty("fileContent").GetString(),
            analysisHash = proposal.GetProperty("analysis").GetProperty("analysisHash").GetString(),
            paths = Array.Empty<object>()
        });
        await AssertValidationAsync(noPaths, "Assistant.PathRequired");

        Assert.Empty(await ItemsAsync(client, AutomationsUrl));
        Assert.Empty(await ItemsAsync(client, WorkspacesUrl));
    }

    [Fact]
    public async Task Creation_refuses_a_proposal_that_was_tampered_with_after_the_review()
    {
        if (!FakeClaude.IsSupported) return;
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (proposal, folder) = await ProposeAsync(client);
        var body = CreateBody(proposal, folder);
        var tampered = proposal.GetProperty("fileContent").GetString()!.Replace("Relatório do assistente", "Outro nome");

        var response = await client.PostAsJsonAsync($"{Base}/create", new
        {
            fileContent = tampered,
            analysisHash = proposal.GetProperty("analysis").GetProperty("analysisHash").GetString(),
            paths = new[] { new { key = "downloads", path = folder } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(body);
        Assert.Empty(await ItemsAsync(client, AutomationsUrl));
    }

    [Fact]
    public async Task A_failure_after_creating_things_undoes_everything_this_request_created()
    {
        if (!FakeClaude.IsSupported) return;
        // A proposta espera um repositório git, mas o caminho é uma pasta comum: a pendência não resolve depois da importação.
        var (factory, _) = NewInstance("assistente-proposta-repositorio.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (proposal, folder) = await ProposeAsync(client);

        var response = await client.PostAsJsonAsync($"{Base}/create", CreateBody(proposal, folder));

        Assert.False(response.IsSuccessStatusCode);
        Assert.Empty(await ItemsAsync(client, AutomationsUrl));
        Assert.Empty(await ItemsAsync(client, WorkspacesUrl));
    }
}
