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
    private const string Base = "/api/v1/assistant/conversations";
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

    private static string Say(string text) => text;

    private Guid _conversationId;

    private static async Task<Guid> StartAsync(HttpClient client, Guid? automationId = null)
    {
        var created = await ReadAsync(await client.PostAsJsonAsync(Base, new { automationId }));
        return created.GetProperty("id").GetGuid();
    }

    /// <summary>Manda a mensagem numa conversa nova (ou na dada) e deixa o id dela em <c>_conversationId</c>.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpClient client, string text, object[]? paths = null, Guid? conversationId = null)
    {
        _conversationId = conversationId ?? await StartAsync(client);
        return await client.PostAsJsonAsync($"{Base}/{_conversationId}/messages", new { content = text, paths = paths ?? [] });
    }

    /// <summary>A resposta tipada do Claude dentro do que o envio gravou.</summary>
    private static async Task<JsonElement> ReplyAsync(HttpResponseMessage response)
    {
        var exchange = await ReadAsync(response);
        return exchange.GetProperty("assistant").GetProperty("reply").Clone();
    }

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
        var (factory, fake) = NewInstance("assistente-pergunta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var reply = await ReplyAsync(await SendAsync(client, Say("corrigir bugs no meu repositório do archdraw")));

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
    public async Task The_stored_conversation_has_limits_and_an_empty_message_is_refused()
    {
        var (factory, fake) = NewInstance("assistente-pergunta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var tooBig = await SendAsync(client, new string('a', 20_001));
        await AssertValidationAsync(tooBig, "Assistant.ConversationTooLong");

        var empty = await SendAsync(client, "   ");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        // 12 trocas de 2 mensagens enchem as 24; a próxima é recusada e nada é gravado.
        var id = await StartAsync(client);
        for (var i = 0; i < 12; i++)
            (await SendAsync(client, $"mensagem {i}", conversationId: id)).EnsureSuccessStatusCode();
        await AssertValidationAsync(await SendAsync(client, "mais uma", conversationId: id), "Assistant.ConversationTooLong");

        var stored = await ReadAsync(await client.GetAsync($"{Base}/{id}"));
        Assert.Equal(24, stored.GetProperty("messages").GetArrayLength());
        Assert.True(stored.GetProperty("limitReached").GetBoolean());
        Assert.Equal(12, fake!.CallCount);
    }

    [Fact]
    public async Task A_valid_proposal_comes_with_the_review_summary_and_the_validated_path_facts()
    {
        var (factory, fake) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = NewFolder();
        File.WriteAllText(Path.Combine(folder, "README.md"), "x");

        var reply = await ReplyAsync(await SendAsync(client, Say("relatório a cada hora em Downloads"), [new { key = "downloads", path = folder }]));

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
        var (factory, fake) = NewInstance("assistente-proposta-irrestrita.jsonl", "assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var folder = NewFolder();

        var reply = await ReplyAsync(await SendAsync(client, Say("relatório"), [new { key = "downloads", path = folder }]));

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

        var facts = await ReadAsync(await client.PostAsJsonAsync($"{Base}/{await StartAsync(client)}/paths/validate", new { key = "projeto", path = folder }));
        Assert.Equal("Folder", facts.GetProperty("kind").GetString());
        Assert.Equal("projeto", facts.GetProperty("name").GetString());
        Assert.Equal(["package.json"], facts.GetProperty("projectFiles").EnumerateArray().Select(f => f.GetString()!).ToArray());
        Assert.DoesNotContain("segredo.txt", facts.GetRawText());

        var missing = await client.PostAsJsonAsync($"{Base}/{await StartAsync(client)}/paths/validate", new { key = "x", path = _temp.Combine("nao-existe") });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        var home = await client.PostAsJsonAsync($"{Base}/{await StartAsync(client)}/paths/validate", new { key = "x", path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) });
        Assert.Equal(HttpStatusCode.BadRequest, home.StatusCode);

        var notRepository = await client.PostAsJsonAsync($"{Base}/{await StartAsync(client)}/paths/validate", new { key = "x", path = folder, expects = "Repository" });
        await AssertValidationAsync(notRepository, "Assistant.NotARepository");
    }

    // ---------- criação

    private static async Task<JsonElement[]> ItemsAsync(HttpClient client, string url)
    {
        var page = await ReadAsync(await client.GetAsync(url));
        return page.GetProperty("items").EnumerateArray().Select(i => i.Clone()).ToArray();
    }

    private async Task<(Guid ConversationId, Guid MessageId, string Folder)> ProposeAsync(HttpClient client)
    {
        var folder = NewFolder();
        var exchange = await ReadAsync(await SendAsync(client, Say("relatório"), [new { key = "downloads", path = folder }]));
        return (_conversationId, exchange.GetProperty("assistant").GetProperty("id").GetGuid(), folder);
    }

    private static Task<HttpResponseMessage> ApplyAsync(HttpClient client, Guid conversationId, Guid messageId, string? newName = null)
        => client.PostAsJsonAsync($"{Base}/{conversationId}/messages/{messageId}/apply", new { newName });

    private static async Task<JsonElement> MessageAsync(HttpClient client, Guid conversationId, Guid messageId)
    {
        var conversation = await ReadAsync(await client.GetAsync($"{Base}/{conversationId}"));
        return conversation.GetProperty("messages").EnumerateArray().Single(m => m.GetProperty("id").GetGuid() == messageId).Clone();
    }

    [Fact]
    public async Task Confirming_creates_a_draft_registers_the_workspace_and_resolves_the_pendency_without_activating()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, folder) = await ProposeAsync(client);

        var automation = await ReadAsync(await ApplyAsync(client, conversationId, messageId));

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
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, folder) = await ProposeAsync(client);
        var existing = await ReadAsync(await client.PostAsJsonAsync(WorkspacesUrl, new { name = "Minha pasta", path = folder }));

        var automation = await ReadAsync(await ApplyAsync(client, conversationId, messageId));

        Assert.Single(await ItemsAsync(client, WorkspacesUrl));
        Assert.Equal(existing.GetProperty("id").GetGuid(), automation.GetProperty("definition").GetProperty("steps")[0].GetProperty("workspaceId").GetGuid());
    }

    [Fact]
    public async Task An_existing_name_asks_for_a_new_one_and_never_replaces()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl", "assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var first = await ProposeAsync(client);
        (await ApplyAsync(client, first.ConversationId, first.MessageId)).EnsureSuccessStatusCode();

        // Outra conversa propõe o mesmo nome.
        var second = await ProposeAsync(client);
        var conflict = await ApplyAsync(client, second.ConversationId, second.MessageId);
        await conflict.AssertProblemAsync(HttpStatusCode.Conflict, "Assistant.NameInUse");
        Assert.Equal("Pending", (await MessageAsync(client, second.ConversationId, second.MessageId)).GetProperty("proposalState").GetString());

        var copy = await ReadAsync(await ApplyAsync(client, second.ConversationId, second.MessageId, newName: "Relatório 2"));
        Assert.Equal("Relatório 2", copy.GetProperty("definition").GetProperty("name").GetString());
        Assert.Equal(2, (await ItemsAsync(client, AutomationsUrl)).Length);
        Assert.Single(await ItemsAsync(client, WorkspacesUrl));
    }

    [Fact]
    public async Task A_path_that_disappeared_refuses_the_creation_creates_nothing_and_keeps_the_proposal_pending()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, folder) = await ProposeAsync(client);

        Directory.Delete(folder);
        await AssertValidationAsync(await ApplyAsync(client, conversationId, messageId), "Assistant.PathNotUsable");

        Assert.Empty(await ItemsAsync(client, AutomationsUrl));
        Assert.Empty(await ItemsAsync(client, WorkspacesUrl));
        Assert.Equal("Pending", (await MessageAsync(client, conversationId, messageId)).GetProperty("proposalState").GetString());
    }

    [Fact]
    public async Task A_failure_after_creating_things_undoes_everything_this_request_created()
    {
        // A proposta espera um repositório git, mas o caminho é uma pasta comum: a pendência não resolve depois da importação.
        var (factory, _) = NewInstance("assistente-proposta-repositorio.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, _) = await ProposeAsync(client);

        var response = await ApplyAsync(client, conversationId, messageId);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Empty(await ItemsAsync(client, AutomationsUrl));
        Assert.Empty(await ItemsAsync(client, WorkspacesUrl));
        Assert.Equal("Pending", (await MessageAsync(client, conversationId, messageId)).GetProperty("proposalState").GetString());
    }

    // ---------- conversas gravadas e aplicação única (RN-I14 a RN-I19)

    [Fact]
    public async Task A_conversation_is_stored_listed_reopened_renamed_and_deleted()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, folder) = await ProposeAsync(client);

        var list = await ItemsAsync(client, Base);
        var summary = Assert.Single(list);
        Assert.Equal("relatório", summary.GetProperty("title").GetString());

        var reopened = await ReadAsync(await client.GetAsync($"{Base}/{conversationId}"));
        var messages = reopened.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Equal(2, messages.Length);
        Assert.Equal("User", messages[0].GetProperty("role").GetString());
        Assert.Equal("proposal", messages[1].GetProperty("reply").GetProperty("kind").GetString());
        Assert.Equal("Pending", messages[1].GetProperty("proposalState").GetString());
        Assert.Equal(messageId, messages[1].GetProperty("id").GetGuid());
        Assert.Equal("downloads", reopened.GetProperty("paths")[0].GetProperty("key").GetString());
        Assert.Equal(new DirectoryInfo(folder).Name, new DirectoryInfo(reopened.GetProperty("paths")[0].GetProperty("path").GetString()!).Name);

        var renamed = await ReadAsync(await client.PatchAsJsonAsync($"{Base}/{conversationId}", new { title = "Meu relatório" }));
        Assert.Equal("Meu relatório", renamed.GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync($"{Base}/{conversationId}", new { title = " " })).StatusCode);

        (await ApplyAsync(client, conversationId, messageId)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Base}/{conversationId}")).StatusCode);
        Assert.Empty(await ItemsAsync(client, Base));
        Assert.Single(await ItemsAsync(client, AutomationsUrl)); // a automação criada permanece
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Base}/{conversationId}")).StatusCode);
    }

    [Fact]
    public async Task An_error_or_a_failed_reply_stores_no_message()
    {
        var (factory, _) = NewInstance("assistente-malformada.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await SendAsync(client, "relatório");
        await response.AssertProblemAsync(HttpStatusCode.BadGateway, "Assistant.NoUsableReply");

        var stored = await ReadAsync(await client.GetAsync($"{Base}/{_conversationId}"));
        Assert.Empty(stored.GetProperty("messages").EnumerateArray());
    }

    [Fact]
    public async Task An_applied_proposal_cannot_be_applied_again_even_when_the_conversation_is_reopened()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, _) = await ProposeAsync(client);

        var created = await ReadAsync(await ApplyAsync(client, conversationId, messageId));

        var again = await ApplyAsync(client, conversationId, messageId, newName: "Outro nome");
        await again.AssertProblemAsync(HttpStatusCode.Conflict, "AssistantConversation.AlreadyApplied");
        Assert.Single(await ItemsAsync(client, AutomationsUrl));

        var message = await MessageAsync(client, conversationId, messageId);
        Assert.Equal("Applied", message.GetProperty("proposalState").GetString());
        Assert.Equal(created.GetProperty("id").GetGuid(), message.GetProperty("appliedAutomationId").GetGuid());
        Assert.NotEqual(JsonValueKind.Null, message.GetProperty("appliedAtUtc").ValueKind);

        // Descartar uma aplicada também é recusado.
        var discard = await client.PostAsync($"{Base}/{conversationId}/messages/{messageId}/discard", null);
        await discard.AssertProblemAsync(HttpStatusCode.Conflict, "AssistantConversation.AlreadyApplied");
    }

    [Fact]
    public async Task Two_simultaneous_confirmations_apply_only_once()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, _) = await ProposeAsync(client);

        var responses = await Task.WhenAll(
            ApplyAsync(client, conversationId, messageId, "A"), ApplyAsync(client, conversationId, messageId, "B"));

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Single(await ItemsAsync(client, AutomationsUrl));
    }

    [Fact]
    public async Task A_creation_conversation_becomes_an_edit_of_the_created_automation_and_a_new_proposal_supersedes_the_old_one()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl", "assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, folder) = await ProposeAsync(client);

        // Pedir ajuste: a proposta anterior fica substituída e só a nova pode ser aplicada.
        var adjusted = await ReadAsync(await SendAsync(client, "ajuste o horário", conversationId: conversationId));
        var secondId = adjusted.GetProperty("assistant").GetProperty("id").GetGuid();
        Assert.Equal("Superseded", (await MessageAsync(client, conversationId, messageId)).GetProperty("proposalState").GetString());
        await (await ApplyAsync(client, conversationId, messageId)).AssertProblemAsync(HttpStatusCode.Conflict, "AssistantConversation.NotPending");

        var created = await ReadAsync(await ApplyAsync(client, conversationId, secondId));
        var conversation = await ReadAsync(await client.GetAsync($"{Base}/{conversationId}"));
        Assert.Equal(created.GetProperty("id").GetGuid(), conversation.GetProperty("targetAutomationId").GetGuid());
        Assert.Equal("Relatório do assistente", conversation.GetProperty("targetAutomationName").GetString());
        Assert.False(conversation.GetProperty("targetMissing").GetBoolean());
        Assert.NotNull(folder);
    }

    [Fact]
    public async Task The_target_is_fixed_after_the_first_message_and_a_deleted_target_blocks_new_proposals()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, _) = await ProposeAsync(client);
        var created = await ReadAsync(await ApplyAsync(client, conversationId, messageId));
        var automationId = created.GetProperty("id").GetGuid();

        var deletion = new HttpRequestMessage(HttpMethod.Delete, $"{AutomationsUrl}/{automationId}")
        {
            Content = JsonContent.Create(new { confirm = true, keepHistory = false })
        };
        (await client.SendAsync(deletion)).EnsureSuccessStatusCode();

        var conversation = await ReadAsync(await client.GetAsync($"{Base}/{conversationId}"));
        Assert.True(conversation.GetProperty("targetMissing").GetBoolean());
        var send = await SendAsync(client, "mude algo", conversationId: conversationId);
        await send.AssertProblemAsync(HttpStatusCode.Conflict, "AssistantConversation.TargetMissing");

        var unknown = await client.PostAsJsonAsync(Base, new { automationId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task A_discarded_proposal_cannot_be_applied()
    {
        var (factory, _) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (conversationId, messageId, _) = await ProposeAsync(client);

        var discarded = await ReadAsync(await client.PostAsync($"{Base}/{conversationId}/messages/{messageId}/discard", null));
        Assert.Equal("Discarded", discarded.GetProperty("proposalState").GetString());

        await (await ApplyAsync(client, conversationId, messageId)).AssertProblemAsync(HttpStatusCode.Conflict, "AssistantConversation.NotPending");
        Assert.Empty(await ItemsAsync(client, AutomationsUrl));
    }

    // ---------- alvo deduzido pelo Claude (RN-I15)

    private async Task<Guid> CreateExistingAsync(HttpClient client)
    {
        var (conversationId, messageId, _) = await ProposeAsync(client);
        var created = await ReadAsync(await ApplyAsync(client, conversationId, messageId));
        return created.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Without_a_target_the_claude_sees_the_existing_automations_and_a_creation_leaves_the_conversation_without_one()
    {
        var (factory, fake) = NewInstance("assistente-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var exchange = await ReadAsync(await SendAsync(client, "relatório a cada hora", [new { key = "downloads", path = NewFolder() }]));

        Assert.Contains("<automacoes_existentes>", fake!.StandardInput);
        Assert.Contains("(nenhuma automação existe ainda)", fake.StandardInput);
        Assert.Contains("Criar ou editar", fake.Arguments.Single(a => a.StartsWith("--append-system-prompt")));
        Assert.Equal(JsonValueKind.Null, exchange.GetProperty("targetAutomationId").ValueKind);
        Assert.Equal(1, fake.CallCount);
    }

    [Fact]
    public async Task The_claude_deduces_that_the_user_wants_to_edit_an_existing_automation_and_the_proposal_is_redone_on_top_of_it()
    {
        var (factory, fake) = NewInstance("assistente-proposta.jsonl", "assistente-alvo-proposta.jsonl", "assistente-edicao-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automationId = await CreateExistingAsync(client);

        var exchange = await ReadAsync(await SendAsync(client, "troque a frequência do Relatório do assistente para a cada 2 horas"));
        var conversationId = _conversationId;

        // 1 (criação) + a resposta com o alvo + o turno refeito com a automação carregada.
        Assert.Equal(3, fake!.CallCount);
        var first = fake.StandardInputOf(2);
        Assert.Contains("<automacoes_existentes>", first);
        Assert.Contains("\"Relatório do assistente\"", first);
        Assert.DoesNotContain("<automacao_atual>", first);
        var redone = fake.StandardInputOf(3);
        Assert.Contains("<automacao_atual>", redone);
        Assert.DoesNotContain("<automacoes_existentes>", redone);

        Assert.Equal(automationId, exchange.GetProperty("targetAutomationId").GetGuid());
        Assert.Equal("Relatório do assistente", exchange.GetProperty("targetAutomationName").GetString());
        var assistant = exchange.GetProperty("assistant");
        Assert.Equal("Pending", assistant.GetProperty("proposalState").GetString());
        Assert.Contains("2 horas", assistant.GetProperty("reply").GetProperty("message").GetString());

        // O alvo ficou gravado: reabrir a conversa o mostra e aplicar edita a automação (sem criar outra).
        var reopened = await ReadAsync(await client.GetAsync($"{Base}/{conversationId}"));
        Assert.Equal(automationId, reopened.GetProperty("targetAutomationId").GetGuid());
        var applied = await ReadAsync(await ApplyAsync(client, conversationId, assistant.GetProperty("id").GetGuid()));
        Assert.Equal(automationId, applied.GetProperty("id").GetGuid());
        Assert.Equal("Draft", applied.GetProperty("status").GetString());
        Assert.Equal(120, applied.GetProperty("definition").GetProperty("triggers")[0].GetProperty("schedule").GetProperty("everyMinutes").GetInt32());
        Assert.Single(await ItemsAsync(client, AutomationsUrl));
    }

    [Fact]
    public async Task A_question_that_names_the_target_stores_it_and_supersedes_the_creation_proposal_made_before()
    {
        var (factory, fake) = NewInstance("assistente-proposta.jsonl", "assistente-proposta.jsonl", "assistente-alvo-pergunta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automationId = await CreateExistingAsync(client);

        // Uma proposta de criação fica pendente; depois a pessoa fala da automação que já existe.
        var (conversationId, pendingId, _) = await ProposeAsync(client);
        var exchange = await ReadAsync(await SendAsync(client, "na verdade quero mudar o Relatório do assistente", conversationId: conversationId));

        Assert.Equal(3, fake!.CallCount); // só a pergunta: sem refazer o turno
        Assert.Equal(automationId, exchange.GetProperty("targetAutomationId").GetGuid());
        Assert.Equal("question", exchange.GetProperty("assistant").GetProperty("reply").GetProperty("kind").GetString());
        Assert.Equal("Superseded", (await MessageAsync(client, conversationId, pendingId)).GetProperty("proposalState").GetString());
        await (await ApplyAsync(client, conversationId, pendingId)).AssertProblemAsync(HttpStatusCode.Conflict, "AssistantConversation.NotPending");
    }

    [Fact]
    public async Task A_target_that_is_not_in_the_list_goes_back_to_the_claude_and_nothing_is_stored()
    {
        var (factory, fake) = NewInstance("assistente-alvo-inexistente.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await SendAsync(client, "mude a automação fantasma", [new { key = "downloads", path = NewFolder() }]);

        await response.AssertProblemAsync(HttpStatusCode.BadGateway, "Assistant.NoUsableReply");
        Assert.Equal(3, fake!.CallCount);
        Assert.Contains("Automação que não existe", fake.StandardInputOf(2));
        Assert.Contains("<correcao>", fake.StandardInputOf(2));
        var stored = await ReadAsync(await client.GetAsync($"{Base}/{_conversationId}"));
        Assert.Empty(stored.GetProperty("messages").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, stored.GetProperty("targetAutomationId").ValueKind);
    }

    [Fact]
    public async Task A_conversation_started_from_the_editor_already_has_the_target_and_never_sees_the_list()
    {
        var (factory, fake) = NewInstance("assistente-proposta.jsonl", "assistente-edicao-proposta.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();
        var automationId = await CreateExistingAsync(client);

        var conversationId = await StartAsync(client, automationId);
        var exchange = await ReadAsync(await SendAsync(client, "troque a frequência para 2 horas", conversationId: conversationId));

        Assert.Equal(2, fake!.CallCount);
        var input = fake.StandardInputOf(2);
        Assert.Contains("<automacao_atual>", input);
        Assert.DoesNotContain("<automacoes_existentes>", input);
        Assert.Equal(automationId, exchange.GetProperty("targetAutomationId").GetGuid());
    }
}
