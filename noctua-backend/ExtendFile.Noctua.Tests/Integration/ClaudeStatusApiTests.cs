using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class ClaudeStatusApiTests : IDisposable
{
    private const string StatusUrl = "/api/v1/instance/status";
    private const string TestModelUrl = "/api/v1/instance/claude/test-model";
    private const string ApiKey = "sk-ant-api03-CHAVE-QUE-NUNCA-PODE-VAZAR-987";

    private readonly TempDirectory _temp = new();
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        _temp.Dispose();
    }

    /// <summary>Fábrica cujo "claude" é o CLI falso (ou nenhum, se <paramref name="fake"/> for nulo).</summary>
    private NoctuaWebApplicationFactory NewFactory(FakeClaude? fake, string? apiKey = null)
    {
        var factory = new NoctuaWebApplicationFactory
        {
            ConfigureServices = fake is null
                ? null
                : services => services.AddSingleton(ClaudeTestKit.Settings(
                    fake.ScriptPath, name => name == "ANTHROPIC_API_KEY" ? apiKey : null))
        };
        _disposables.Add(factory);
        return factory;
    }

    private static async Task<JsonElement> ClaudeBlockAsync(HttpClient client)
    {
        var response = await client.GetAsync(StatusUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("claudeCode").Clone();
    }

    // ---------- bloco claudeCode do status

    [Fact]
    public async Task Status_reports_the_installed_claude_code_with_account_access_and_keeps_the_other_fields()
    {
        if (!FakeClaude.IsSupported) return;
        using var factory = NewFactory(FakeClaude.Create(_temp));
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(StatusUrl);

        using var json = await response.ReadJsonAsync();
        var root = json.RootElement;
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("version").GetString()));
        Assert.Equal(factory.Services.GetRequiredService<NoctuaPaths>().Root, root.GetProperty("dataFolder").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("timeZoneId").GetString()));

        var claude = root.GetProperty("claudeCode");
        Assert.True(claude.GetProperty("installed").GetBoolean());
        Assert.Equal("2.1.287", claude.GetProperty("version").GetString());
        Assert.Equal("Account", claude.GetProperty("accessMode").GetString());
        Assert.True(claude.GetProperty("ready").GetBoolean());
        Assert.Equal(JsonValueKind.Null, claude.GetProperty("message").ValueKind);
    }

    [Fact]
    public async Task Status_tells_the_operating_system_of_the_instance_and_lists_system_warnings()
    {
        using var factory = NewFactory(null);
        using var client = await factory.CreateAuthenticatedClientAsync();

        using var json = await (await client.GetAsync(StatusUrl)).ReadJsonAsync();
        var root = json.RootElement;

        var expected = OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";
        Assert.Equal(expected, root.GetProperty("operatingSystem").GetString());
        Assert.Equal(JsonValueKind.Array, root.GetProperty("warnings").ValueKind);
        if (!OperatingSystem.IsWindows())
            Assert.Equal(0, root.GetProperty("warnings").GetArrayLength());
    }

    [Fact]
    public async Task Status_shows_api_key_access_without_ever_exposing_the_key()
    {
        if (!FakeClaude.IsSupported) return;
        using var factory = NewFactory(FakeClaude.Create(_temp), ApiKey);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(StatusUrl);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var claude = json.RootElement.GetProperty("claudeCode");
        Assert.Equal("ApiKey", claude.GetProperty("accessMode").GetString());
        Assert.True(claude.GetProperty("ready").GetBoolean());
        Assert.DoesNotContain(ApiKey, body);
        Assert.DoesNotContain("sk-ant", body);
        Assert.DoesNotContain("CHAVE-QUE-NUNCA", body);
    }

    [Fact]
    public async Task Status_never_shows_the_account_email_or_organisation_even_though_the_cli_prints_them()
    {
        if (!FakeClaude.IsSupported) return;
        using var factory = NewFactory(FakeClaude.Create(_temp));   // o `auth status` do falso traz e-mail e organização falsos
        using var client = await factory.CreateAuthenticatedClientAsync();

        var body = await (await client.GetAsync(StatusUrl)).Content.ReadAsStringAsync();

        foreach (var personal in new[] { "pessoa@exemplo.com", "org-0000", "Org Exemplo", "firstParty" })
            Assert.DoesNotContain(personal, body);
    }

    [Fact]
    public async Task Status_without_claude_code_says_not_found_with_the_install_instruction_and_still_answers_200()
    {
        using var factory = NewFactory(fake: null);   // a fábrica padrão aponta para um binário que não existe
        using var client = await factory.CreateAuthenticatedClientAsync();

        var claude = await ClaudeBlockAsync(client);

        Assert.False(claude.GetProperty("installed").GetBoolean());
        Assert.False(claude.GetProperty("ready").GetBoolean());
        Assert.Equal(JsonValueKind.Null, claude.GetProperty("version").ValueKind);
        Assert.Contains("PATH", claude.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Status_when_not_logged_in_is_not_ready_and_says_how_to_log_in()
    {
        if (!FakeClaude.IsSupported) return;
        using var factory = NewFactory(FakeClaude.Create(_temp, new FakeClaudeOptions { AuthStatusFixture = "auth-status-deslogado.json" }));
        using var client = await factory.CreateAuthenticatedClientAsync();

        var claude = await ClaudeBlockAsync(client);

        Assert.True(claude.GetProperty("installed").GetBoolean());
        Assert.False(claude.GetProperty("ready").GetBoolean());
        Assert.Contains("rode `claude`", claude.GetProperty("message").GetString());
    }

    [Fact]
    public async Task The_public_status_stays_minimal_and_does_not_mention_claude_code()
    {
        if (!FakeClaude.IsSupported) return;
        using var factory = NewFactory(FakeClaude.Create(_temp), ApiKey);
        using var anonymous = factory.CreateClient();

        var body = await (await anonymous.GetAsync("/api/v1/instance/status/public")).Content.ReadAsStringAsync();

        Assert.DoesNotContain("claude", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ApiKey, body);
    }

    // ---------- POST /instance/claude/test-model

    [Fact]
    public async Task Testing_an_accepted_model_returns_accepted_after_a_minimal_call()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "sucesso.jsonl" });
        using var factory = NewFactory(fake);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(TestModelUrl, new { model = "claude-sonnet-5-5" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.True(json.RootElement.GetProperty("accepted").GetBoolean());
        Assert.Equal("claude-sonnet-5-5", json.RootElement.GetProperty("effectiveModel").GetString());
        Assert.Equal(1, fake.CallCount);
        Assert.Equal("claude-sonnet-5-5", fake.Arguments[fake.Arguments.ToList().IndexOf("--model") + 1]);
    }

    [Fact]
    public async Task Testing_a_nonexistent_model_returns_not_accepted_with_the_claude_code_message()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions
        {
            Fixture = "modelo-inexistente.jsonl", StandardErrorFixture = "modelo-inexistente.stderr.txt", ExitCode = 1
        });
        using var factory = NewFactory(fake);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(TestModelUrl, new { model = "modelo-que-nao-existe" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.False(json.RootElement.GetProperty("accepted").GetBoolean());
        Assert.StartsWith("There's an issue with the selected model", json.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task A_test_that_cannot_conclude_returns_409_and_a_configuration_problem_returns_400()
    {
        if (!FakeClaude.IsSupported) return;
        using var limitFactory = NewFactory(FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "limite-de-uso.jsonl", ExitCode = 1 }));
        using var limitClient = await limitFactory.CreateAuthenticatedClientAsync();
        using var loginFactory = NewFactory(FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "nao-autenticado.jsonl", ExitCode = 1 }));
        using var loginClient = await loginFactory.CreateAuthenticatedClientAsync();

        var inconclusive = await limitClient.PostAsJsonAsync(TestModelUrl, new { model = "sonnet" });
        var notLoggedIn = await loginClient.PostAsJsonAsync(TestModelUrl, new { model = "sonnet" });

        await inconclusive.AssertProblemAsync(HttpStatusCode.Conflict, "Claude.TestModel.UsageLimit");
        Assert.Equal(HttpStatusCode.BadRequest, notLoggedIn.StatusCode);
        using var problem = await notLoggedIn.ReadJsonAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Claude.TestModel.NotAuthenticated", out _));
    }

    [Fact]
    public async Task Testing_a_model_without_claude_code_installed_returns_400()
    {
        using var factory = NewFactory(fake: null);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(TestModelUrl, new { model = "sonnet" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await response.ReadJsonAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Claude.TestModel.CliNotFound", out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("--dangerously-skip-permissions")]
    [InlineData("opus; reboot")]
    [InlineData("a b")]
    public async Task An_invalid_model_name_returns_400_and_never_reaches_the_cli(string model)
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "sucesso.jsonl" });
        using var factory = NewFactory(fake);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(TestModelUrl, new { model });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = await response.ReadJsonAsync();
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("request.model", out _));
        Assert.Equal(0, fake.CallCount);
    }

    [Fact]
    public async Task A_body_without_the_model_returns_400()
    {
        using var factory = NewFactory(fake: null);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync(TestModelUrl, new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_test_model_route_requires_the_token()
    {
        using var factory = NewFactory(fake: null);
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        var response = await anonymous.PostAsJsonAsync(TestModelUrl, new { model = "sonnet" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ---------- a chave nunca aparece em lugar nenhum

    [Fact]
    public async Task The_api_key_appears_in_no_response_and_no_log_across_status_and_model_tests()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "sucesso.jsonl" });
        using var factory = NewFactory(fake, ApiKey);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var bodies = new List<string>
        {
            await (await client.GetAsync(StatusUrl)).Content.ReadAsStringAsync(),
            await (await client.PostAsJsonAsync(TestModelUrl, new { model = "sonnet" })).Content.ReadAsStringAsync(),
            await (await client.PostAsJsonAsync(TestModelUrl, new { model = "--invalido" })).Content.ReadAsStringAsync()
        };

        Assert.All(bodies, body => Assert.DoesNotContain("sk-ant", body));

        var logs = Directory.GetFiles(factory.Services.GetRequiredService<NoctuaPaths>().Logs);
        Assert.NotEmpty(logs);
        foreach (var file in logs)
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            Assert.DoesNotContain("sk-ant", await reader.ReadToEndAsync());
        }

        // E o Noctua não injeta a chave no processo do CLI: só passa adiante o ambiente que já existia.
        Assert.Equal(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") is not null, fake.SawApiKey);
        Assert.DoesNotContain(fake.Arguments, a => a.Contains("sk-ant"));
        Assert.DoesNotContain("sk-ant", fake.StandardInput);
    }
}
