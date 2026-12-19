using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Presentation.CommandLine;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class InstanceAccessTests
{
    private const string SetupUrl = "/api/v1/instance/setup";
    private const string SessionUrl = "/api/v1/instance/session";
    private const string ProtectedUrl = "/api/v1/settings";

    private static async Task<List<AccessToken>> ReadTokensAsync(NoctuaWebApplicationFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Set<AccessToken>().AsNoTracking().OrderBy(t => t.CreatedAtUtc).ToListAsync();
    }

    private static HttpRequestMessage Get(string url, string? token = null, string? host = null, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (host is not null)
            request.Headers.Host = host;
        if (origin is not null)
            request.Headers.TryAddWithoutValidation("Origin", origin);
        return request;
    }

    // ---------- configuração inicial

    [Fact]
    public async Task Setup_returns_the_token_once_and_the_database_keeps_only_its_hash()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync(SetupUrl, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var token = await response.ReadTokenAsync();
        Assert.Matches("^nct_[A-Za-z0-9_-]{43}$", token);

        var stored = Assert.Single(await ReadTokensAsync(factory));
        Assert.True(stored.IsActive);
        Assert.NotEqual(token, stored.TokenHash);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token))), stored.TokenHash);

        // Nenhum byte dos arquivos do banco (inclusive o WAL) contém o token em texto puro.
        var needle = Encoding.UTF8.GetBytes(token);
        var paths = factory.Services.GetRequiredService<NoctuaPaths>();
        foreach (var file in Directory.GetFiles(paths.Root, "noctua.db*"))
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            Assert.True(memory.ToArray().AsSpan().IndexOf(needle) < 0, $"Token em texto puro em {Path.GetFileName(file)}");
        }
    }

    [Fact]
    public async Task Setup_twice_returns_409_and_keeps_the_first_token_working()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var first = await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        var second = await anonymous.PostAsync(SetupUrl, null);

        await second.AssertProblemAsync(HttpStatusCode.Conflict, "Instance.AlreadyConfigured");
        Assert.Single(await ReadTokensAsync(factory));
        using var authenticated = await factory.CreateAuthenticatedClientAsync(first);
        Assert.Equal(HttpStatusCode.OK, (await authenticated.GetAsync(ProtectedUrl)).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_setups_create_exactly_one_token()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => client.PostAsync(SetupUrl, null)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Single(await ReadTokensAsync(factory));
    }

    [Fact]
    public async Task Public_status_tells_whether_setup_is_done_without_a_token()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = factory.CreateClient();

        using (var before = await (await client.GetAsync("/api/v1/instance/status/public")).ReadJsonAsync())
            Assert.False(before.RootElement.GetProperty("configured").GetBoolean());

        await factory.GetTokenAsync();

        using var after = await (await client.GetAsync("/api/v1/instance/status/public")).ReadJsonAsync();
        Assert.True(after.RootElement.GetProperty("configured").GetBoolean());
        Assert.Single(after.RootElement.EnumerateObject());
    }

    // ---------- API exige o token

    [Fact]
    public async Task Request_without_token_is_refused_with_401_and_nothing_runs()
    {
        using var factory = new NoctuaWebApplicationFactory();
        await factory.GetTokenAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(ProtectedUrl);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "Auth.Unauthorized");
        Assert.Contains("Bearer", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Request_with_the_valid_token_is_processed()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ProtectedUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/instance/health")).StatusCode);
    }

    [Theory]
    [InlineData("nct_tokenquenaoexiste000000000000000000000000000")]
    [InlineData("kdp_umtokendeoutrosistema0000000000000000000000")]
    [InlineData("qualquer-coisa")]
    public async Task Request_with_a_wrong_token_is_refused(string wrongToken)
    {
        using var factory = new NoctuaWebApplicationFactory();
        await factory.GetTokenAsync();
        using var client = factory.CreateClient();

        var response = await client.SendAsync(Get(ProtectedUrl, wrongToken));

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "Auth.Unauthorized");
    }

    [Fact]
    public async Task Other_authorization_schemes_are_not_accepted()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ProtectedUrl)).StatusCode);
    }

    [Fact]
    public async Task Every_protected_route_is_refused_without_token_including_unknown_api_paths()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();
        using var authenticated = await factory.CreateAuthenticatedClientAsync(token);

        foreach (var url in new[] { "/api/v1/instance/health", "/api/v1/instance/status", "/api/v1/settings", "/api/v1/test/error/ok", "/api/v1/nao-existe" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await authenticated.GetAsync("/api/v1/nao-existe")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/v1/instance/token/rotate", null)).StatusCode);
    }

    [Fact]
    public async Task Token_in_the_query_string_is_ignored_outside_the_hub()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/v1/settings?access_token={token}");

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "Auth.Unauthorized");
    }

    // ---------- hub

    [Fact]
    public async Task Hub_accepts_the_token_in_the_query_and_refuses_connections_without_it()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();

        await using var allowed = HubClient.Build(factory, token);
        await allowed.StartAsync();
        Assert.Equal(HubConnectionState.Connected, allowed.State);

        await using var anonymous = HubClient.Build(factory, token: null);
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => anonymous.StartAsync());

        await using var wrong = HubClient.Build(factory, "nct_tokenquenaoexiste000000000000000000000000000");
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => wrong.StartAsync());
    }

    // ---------- DNS rebinding e CORS

    [Fact]
    public async Task Forged_host_is_refused_with_400_even_with_a_valid_token()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = factory.CreateClient();

        var response = await client.SendAsync(Get(ProtectedUrl, token, host: "evil.example:15000"));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "Host.NotAllowed");
    }

    [Theory]
    [InlineData("evil.example")]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.1:8080")]
    [InlineData("localhost:8080")]
    [InlineData("127.0.0.1.evil.example:15000")]
    [InlineData("evil.example:15000")]
    [InlineData("noctua.localhost")]                    // sem a porta
    [InlineData("noctua.localhost:8080")]
    [InlineData("outro.localhost:15000")]               // só o nome fixo, não qualquer *.localhost
    [InlineData("noctua.localhost.evil.example:15000")]
    [InlineData("evil-noctua.localhost:15000")]
    public async Task Hosts_other_than_loopback_on_the_configured_port_are_refused_everywhere(string host)
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = factory.CreateClient();

        foreach (var url in new[] { ProtectedUrl, "/", "/api/v1/instance/status/public", "/hubs/noctua/negotiate" })
        {
            var response = await client.SendAsync(Get(url, host: host));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("127.0.0.1:15000")]
    [InlineData("localhost:15000")]
    [InlineData("LOCALHOST:15000")]
    [InlineData("noctua.localhost:15000")]
    [InlineData("NOCTUA.LOCALHOST:15000")]
    public async Task Loopback_hosts_on_the_configured_port_are_accepted(string host)
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = factory.CreateClient();

        var response = await client.SendAsync(Get(ProtectedUrl, token, host));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Preflight_from_another_site_gets_no_cors_permission()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = factory.CreateClient();

        var preflight = new HttpRequestMessage(HttpMethod.Options, ProtectedUrl);
        preflight.Headers.TryAddWithoutValidation("Origin", "https://site.qualquer");
        preflight.Headers.TryAddWithoutValidation("Access-Control-Request-Method", "GET");
        preflight.Headers.TryAddWithoutValidation("Access-Control-Request-Headers", "authorization");
        var response = await client.SendAsync(preflight);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Headers"));

        var simple = await client.SendAsync(Get(ProtectedUrl, token, origin: "https://site.qualquer"));
        Assert.False(simple.Headers.Contains("Access-Control-Allow-Origin"));
    }

    // ---------- origem da configuração inicial

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://127.0.0.1.evil.example")]
    [InlineData("http://localhost.evil.example:15000")]
    [InlineData("http://outro.localhost:15000")]
    [InlineData("http://noctua.localhost.evil.example:15000")]
    [InlineData("null")]
    [InlineData("file://")]
    public async Task Setup_from_an_external_origin_is_refused_with_403_and_creates_nothing(string origin)
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, SetupUrl);
        request.Headers.TryAddWithoutValidation("Origin", origin);

        var response = await client.SendAsync(request);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "Origin.NotAllowed");
        Assert.Empty(await ReadTokensAsync(factory));
    }

    [Theory]
    [InlineData("http://127.0.0.1:15000")]
    [InlineData("http://localhost:15000")]
    [InlineData("http://localhost:5173")]   // Vite em desenvolvimento
    [InlineData("http://noctua.localhost:15000")]
    public async Task Setup_from_a_local_origin_is_accepted(string origin)
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, SetupUrl);
        request.Headers.TryAddWithoutValidation("Origin", origin);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await ReadTokensAsync(factory));
    }

    // ---------- rotação

    [Fact]
    public async Task Rotating_invalidates_the_old_token_and_returns_a_new_one_once()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var oldToken = await factory.GetTokenAsync();
        using var oldClient = await factory.CreateAuthenticatedClientAsync(oldToken);

        var rotate = await oldClient.PostAsync("/api/v1/instance/token/rotate", null);

        Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
        var newToken = await rotate.ReadTokenAsync();
        Assert.NotEqual(oldToken, newToken);
        Assert.Matches("^nct_[A-Za-z0-9_-]{43}$", newToken);

        Assert.Equal(HttpStatusCode.Unauthorized, (await oldClient.GetAsync(ProtectedUrl)).StatusCode);
        using var newClient = await factory.CreateAuthenticatedClientAsync(newToken);
        Assert.Equal(HttpStatusCode.OK, (await newClient.GetAsync(ProtectedUrl)).StatusCode);

        var tokens = await ReadTokensAsync(factory);
        Assert.Equal(2, tokens.Count);
        Assert.Single(tokens, t => t.IsActive);
        Assert.NotNull(tokens[0].RevokedAtUtc);
    }

    [Fact]
    public async Task Rotating_drops_hub_connections_opened_with_the_old_token()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var oldToken = await factory.GetTokenAsync();
        await using var oldConnection = HubClient.Build(factory, oldToken);
        var closed = new TaskCompletionSource();
        oldConnection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        await oldConnection.StartAsync();

        using var client = await factory.CreateAuthenticatedClientAsync(oldToken);
        var newToken = await (await client.PostAsync("/api/v1/instance/token/rotate", null)).ReadTokenAsync();

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(HubConnectionState.Disconnected, oldConnection.State);

        await using var newConnection = HubClient.Build(factory, newToken);
        await newConnection.StartAsync();
        Assert.Equal(HubConnectionState.Connected, newConnection.State);
    }

    [Fact]
    public async Task Concurrent_rotations_leave_a_single_active_token()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = await factory.CreateAuthenticatedClientAsync(token);

        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => client.PostAsync("/api/v1/instance/token/rotate", null)));

        Assert.Single((await ReadTokensAsync(factory)), t => t.IsActive);
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized or HttpStatusCode.Conflict));
    }

    // ---------- redefinição pela linha de comando

    [Fact]
    public async Task Reset_removes_the_token_and_reopens_setup_without_losing_other_data()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var oldToken = await factory.GetTokenAsync();
        using var client = await factory.CreateAuthenticatedClientAsync(oldToken);
        var edit = await client.PutAsJsonAsync(ProtectedUrl, SettingsApiTests.ValidSettings(timeZoneId: "Europe/Lisbon", maxConcurrentRuns: 7));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        var removed = await CommandLineCommands.ResetTokenAsync(factory.Services);

        Assert.Equal(1, removed);
        Assert.Empty(await ReadTokensAsync(factory));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ProtectedUrl)).StatusCode);
        using var anonymous = factory.CreateClient();
        using (var status = await (await anonymous.GetAsync("/api/v1/instance/status/public")).ReadJsonAsync())
            Assert.False(status.RootElement.GetProperty("configured").GetBoolean());

        var setup = await anonymous.PostAsync(SetupUrl, null);
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        var newToken = await setup.ReadTokenAsync();
        Assert.NotEqual(oldToken, newToken);

        using var newClient = await factory.CreateAuthenticatedClientAsync(newToken);
        using var settings = await (await newClient.GetAsync(ProtectedUrl)).ReadJsonAsync();
        Assert.Equal("Europe/Lisbon", settings.RootElement.GetProperty("timeZoneId").GetString());
        Assert.Equal(7, settings.RootElement.GetProperty("limits").GetProperty("maxConcurrentRuns").GetInt32());
    }

    [Fact]
    public async Task Reset_on_a_fresh_instance_removes_nothing()
    {
        using var factory = new NoctuaWebApplicationFactory();
        _ = factory.CreateClient();

        Assert.Equal(0, await CommandLineCommands.ResetTokenAsync(factory.Services));
    }

    // ---------- sessão automática (um token por navegador)

    [Fact]
    public async Task Session_on_a_fresh_instance_configures_it_and_returns_a_working_token()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var anonymous = factory.CreateClient();

        var response = await anonymous.PostAsync(SessionUrl, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var client = await factory.CreateAuthenticatedClientAsync(await response.ReadTokenAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ProtectedUrl)).StatusCode);
        Assert.Single(await ReadTokensAsync(factory));
    }

    [Fact]
    public async Task Session_on_a_configured_instance_adds_a_token_without_invalidating_the_others()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var first = await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        var response = await anonymous.PostAsync(SessionUrl, null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var second = await response.ReadTokenAsync();
        Assert.NotEqual(first, second);
        Assert.Equal(2, (await ReadTokensAsync(factory)).Count(t => t.IsActive));
        foreach (var token in new[] { first, second })
        {
            using var client = await factory.CreateAuthenticatedClientAsync(token);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ProtectedUrl)).StatusCode);
        }
    }

    [Fact]
    public async Task Rotate_invalidates_every_token_and_the_session_gives_the_browser_a_new_one()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var first = await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();
        var second = await (await anonymous.PostAsync(SessionUrl, null)).ReadTokenAsync();
        using var client = await factory.CreateAuthenticatedClientAsync(first);

        var rotated = await client.PostAsync("/api/v1/instance/token/rotate", null);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);

        foreach (var token in new[] { first, second })
        {
            using var old = await factory.CreateAuthenticatedClientAsync(token);
            Assert.Equal(HttpStatusCode.Unauthorized, (await old.GetAsync(ProtectedUrl)).StatusCode);
        }
        var recovered = await (await anonymous.PostAsync(SessionUrl, null)).ReadTokenAsync();
        using var fresh = await factory.CreateAuthenticatedClientAsync(recovered);
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync(ProtectedUrl)).StatusCode);
    }

    [Theory]
    [InlineData("https://site.qualquer")]
    [InlineData("http://localhost.evil.com")]
    public async Task Session_refuses_pages_from_other_sites_and_issues_nothing(string origin)
    {
        using var factory = new NoctuaWebApplicationFactory();
        _ = await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, SessionUrl);
        request.Headers.TryAddWithoutValidation("Origin", origin);

        var response = await anonymous.SendAsync(request);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden, "Origin.NotAllowed");
        Assert.Single(await ReadTokensAsync(factory));
    }

    // ---------- credenciais e segredos

    [Fact]
    public async Task Responses_never_carry_the_token_cookies_or_credentials()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = await factory.CreateAuthenticatedClientAsync(token);
        // O que é credencial: o token, o prefixo de chave de API, a atribuição da variável com valor e senhas. O nome da empresa
        // ("Anthropic") e o nome da variável aparecem legitimamente nas orientações de instalação do Claude Code.
        var forbidden = new[] { token, "nct_", "sk-ant", "ANTHROPIC_API_KEY=", "api_key", "apikey", "password", "senha" };

        foreach (var url in new[] { ProtectedUrl, "/api/v1/instance/status", "/api/v1/instance/status/public", "/api/v1/instance/health" })
        {
            var response = await client.GetAsync(url);
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.All(forbidden, word => Assert.DoesNotContain(word, body, StringComparison.OrdinalIgnoreCase));
            Assert.False(response.Headers.Contains("Set-Cookie"));
        }
    }

    [Fact]
    public async Task Logs_never_contain_the_token()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var token = await factory.GetTokenAsync();
        using var client = factory.CreateClient();
        await client.SendAsync(Get(ProtectedUrl, "nct_tokenerradopararegistrarfalha000000000000000"));
        await client.SendAsync(Get($"/hubs/noctua/negotiate?access_token={token}"));

        var paths = factory.Services.GetRequiredService<NoctuaPaths>();
        var logFiles = Directory.GetFiles(paths.Logs);
        Assert.NotEmpty(logFiles);   // o teste só vale se houve log para inspecionar

        foreach (var file in logFiles)
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var content = await reader.ReadToEndAsync();
            Assert.DoesNotContain(token, content);
            Assert.DoesNotMatch(new Regex("nct_[A-Za-z0-9_-]{43}"), content);
        }
    }
}
