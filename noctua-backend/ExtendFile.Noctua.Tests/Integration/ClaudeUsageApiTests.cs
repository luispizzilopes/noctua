using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Uso do plano (sessão e semana) e perfil de git na API da instância.</summary>
public class ClaudeUsageApiTests : IDisposable
{
    private const string UsageUrl = "/api/v1/instance/claude/usage";
    private const string RefreshUrl = "/api/v1/instance/claude/usage/refresh";
    private const string GitUrl = "/api/v1/instance/git-profile";

    private readonly TempDirectory _temp = new();
    private readonly List<IDisposable> _disposables = [];

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        _temp.Dispose();
    }

    private NoctuaWebApplicationFactory NewFactory(string? fixture)
    {
        var fake = fixture is null ? null : FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = fixture });
        var factory = new NoctuaWebApplicationFactory
        {
            ConfigureServices = fake is null ? null : services => services.AddSingleton(ClaudeTestKit.Settings(fake.ScriptPath, _ => null))
        };
        _disposables.Add(factory);
        return factory;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.Clone();
    }

    [Fact]
    public async Task Usage_is_empty_until_the_first_call_to_claude_and_never_spends_usage_to_read()
    {
        if (!FakeClaude.IsSupported) return;
        using var factory = NewFactory("sucesso-com-limites.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var usage = await ReadAsync(await client.GetAsync(UsageUrl));

        Assert.Equal(JsonValueKind.Null, usage.GetProperty("fiveHour").ValueKind);
        Assert.Equal(JsonValueKind.Null, usage.GetProperty("sevenDay").ValueKind);
        Assert.Equal(JsonValueKind.Null, usage.GetProperty("capturedAtUtc").ValueKind);
    }

    [Fact]
    public async Task Refreshing_makes_a_minimal_call_and_reports_session_and_weekly_usage()
    {
        if (!FakeClaude.IsSupported) return;
        using var factory = NewFactory("sucesso-com-limites.jsonl");
        using var client = await factory.CreateAuthenticatedClientAsync();

        var refreshed = await ReadAsync(await client.PostAsync(RefreshUrl, null));

        var five = refreshed.GetProperty("fiveHour");
        Assert.Equal(0.12, five.GetProperty("utilization").GetDouble());
        Assert.False(five.GetProperty("expired").GetBoolean());
        Assert.Equal(0.55, refreshed.GetProperty("sevenDay").GetProperty("utilization").GetDouble());
        Assert.NotEqual(JsonValueKind.Null, refreshed.GetProperty("capturedAtUtc").ValueKind);

        // A leitura seguinte devolve o mesmo valor sem nova chamada.
        var again = await ReadAsync(await client.GetAsync(UsageUrl));
        Assert.Equal(0.55, again.GetProperty("sevenDay").GetProperty("utilization").GetDouble());
    }

    [Fact]
    public async Task Without_a_usable_claude_the_refresh_is_refused_with_409()
    {
        using var factory = NewFactory(null);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync(RefreshUrl, null);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Assistant.ClaudeUnavailable");
    }

    [Fact]
    public async Task Git_profile_returns_name_and_email_fields_even_when_not_configured()
    {
        using var factory = NewFactory(null);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var profile = await ReadAsync(await client.GetAsync(GitUrl));

        Assert.True(profile.TryGetProperty("name", out _));
        Assert.True(profile.TryGetProperty("email", out _));
    }

    [Fact]
    public async Task All_three_endpoints_require_the_token()
    {
        using var factory = NewFactory(null);
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(UsageUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(RefreshUrl, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(GitUrl)).StatusCode);
    }
}
