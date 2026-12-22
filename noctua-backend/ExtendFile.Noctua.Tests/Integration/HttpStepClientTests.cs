using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>O cliente HTTP real e o guarda de destino da instância, contra um servidor local (RN-H05, RN-H10, RN-H11).</summary>
public class HttpStepClientTests : IAsyncLifetime
{
    private readonly NoctuaWebApplicationFactory _factory = new();
    private HttpClient _api = null!;

    public async Task InitializeAsync() => _api = await _factory.CreateAuthenticatedClientAsync();

    public Task DisposeAsync()
    {
        _api.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private IHttpStepClient Sender => _factory.Services.GetRequiredService<IHttpStepClient>();

    private static HttpRequestMessageSpec Spec(string url, HttpVerb method = HttpVerb.Get, TimeSpan? timeout = null, string? body = null, bool verifyTls = true)
        => new(method, url, [], body, body is null ? null : "application/json", timeout ?? TimeSpan.FromSeconds(10), verifyTls, url, [], body);

    private async Task AllowAsync(params string[] hosts)
    {
        var response = await _api.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    // ---------- 4.1 cliente

    [Fact]
    public async Task A_request_to_an_allowed_local_server_returns_status_headers_and_body()
    {
        using var server = new LocalHttpServer(async (_, response) =>
        {
            response.StatusCode = 201;
            response.ContentType = "application/json; charset=utf-8";
            response.Headers["X-Teste"] = "sim";
            await LocalHttpServer.Write(response, """{"id":"42"}""");
        });
        await AllowAsync($"127.0.0.1:{server.Port}");

        var result = await Sender.SendAsync(Spec($"{server.Url}/jobs?x=1", HttpVerb.Post, body: """{"a":1}"""), CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal(201, result.Response!.Status);
        Assert.Equal("""{"id":"42"}""", result.Response.Body);
        Assert.Equal("sim", result.Response.Header("x-teste"));
        var received = Assert.Single(server.Requests);
        Assert.Equal("POST", received.Method);
        Assert.Equal("/jobs", received.Path);
        Assert.Equal("""{"a":1}""", received.Body);
        Assert.Contains("application/json", received.Headers["Content-Type"]);
    }

    [Fact]
    public async Task Redirects_are_followed_and_post_becomes_get_on_303()
    {
        using var server = new LocalHttpServer(async (request, response) =>
        {
            if (request.Path == "/inicio")
            {
                response.StatusCode = 303;
                response.Headers["Location"] = "/fim";
                response.Close();
                return;
            }

            await LocalHttpServer.Write(response, request.Method);
        });
        await AllowAsync($"127.0.0.1:{server.Port}");

        var result = await Sender.SendAsync(Spec($"{server.Url}/inicio", HttpVerb.Post, body: "{}"), CancellationToken.None);

        Assert.Equal("GET", result.Response!.Body);
    }

    [Fact]
    public async Task More_than_five_redirects_fail_as_a_configuration_error()
    {
        using var server = new LocalHttpServer((_, response) =>
        {
            response.StatusCode = 302;
            response.Headers["Location"] = "/de-novo";
            response.Close();
            return Task.CompletedTask;
        });
        await AllowAsync($"127.0.0.1:{server.Port}");

        var result = await Sender.SendAsync(Spec($"{server.Url}/x"), CancellationToken.None);

        Assert.Equal(HttpTransportError.TooManyRedirects, result.Failure!.Error);
        Assert.Equal(6, server.Requests.Count);
    }

    [Fact]
    public async Task A_slow_server_hits_the_timeout()
    {
        using var server = new LocalHttpServer(async (_, response) =>
        {
            await Task.Delay(3000);
            await LocalHttpServer.Write(response, "tarde");
        });
        await AllowAsync($"127.0.0.1:{server.Port}");

        var result = await Sender.SendAsync(Spec($"{server.Url}/x", timeout: TimeSpan.FromMilliseconds(300)), CancellationToken.None);

        Assert.Equal(HttpTransportError.Timeout, result.Failure!.Error);
    }

    [Fact]
    public async Task Cancelling_the_token_aborts_the_request_instead_of_reporting_a_timeout()
    {
        using var server = new LocalHttpServer(async (_, response) =>
        {
            await Task.Delay(3000);
            await LocalHttpServer.Write(response, "tarde");
        });
        await AllowAsync($"127.0.0.1:{server.Port}");
        using var cts = new CancellationTokenSource(200);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Sender.SendAsync(Spec($"{server.Url}/x"), cts.Token));
    }

    [Fact]
    public async Task A_response_over_five_megabytes_is_cut_with_a_clear_failure()
    {
        using var server = new LocalHttpServer((_, response) => LocalHttpServer.Write(response, new string('a', 5 * 1024 * 1024 + 10)));
        await AllowAsync($"127.0.0.1:{server.Port}");

        var result = await Sender.SendAsync(Spec($"{server.Url}/grande"), CancellationToken.None);

        Assert.Equal(HttpTransportError.ResponseTooLarge, result.Failure!.Error);
    }

    [Fact]
    public async Task A_connection_refusal_is_a_network_failure()
    {
        using var closed = new LocalHttpServer((_, response) => LocalHttpServer.Write(response, "x"));
        var port = closed.Port;
        closed.Dispose();
        await AllowAsync($"127.0.0.1:{port}");

        var result = await Sender.SendAsync(Spec($"http://127.0.0.1:{port}/x"), CancellationToken.None);

        Assert.Equal(HttpTransportError.Network, result.Failure!.Error);
    }

    // ---------- 4.2 destino (SSRF)

    [Theory]
    [InlineData("http://127.0.0.1:{port}/x")]
    [InlineData("http://[::ffff:127.0.0.1]:{port}/x")]
    [InlineData("http://localhost:{port}/x")]
    [InlineData("http://0.0.0.0:{port}/x")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://10.0.0.5/")]
    [InlineData("http://192.168.0.10/")]
    public async Task Internal_destinations_are_blocked_without_sending_anything(string template)
    {
        using var server = new LocalHttpServer((_, response) => LocalHttpServer.Write(response, "alcançado"));

        var result = await Sender.SendAsync(Spec(template.Replace("{port}", server.Port.ToString())), CancellationToken.None);

        Assert.Equal(HttpTransportError.DestinationBlocked, result.Failure!.Error);
        Assert.Contains("não é permitido", result.Failure.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task A_redirect_to_a_private_address_is_blocked_before_it_is_requested()
    {
        using var server = new LocalHttpServer((_, response) =>
        {
            response.StatusCode = 302;
            response.Headers["Location"] = "http://192.168.0.10/";
            response.Close();
            return Task.CompletedTask;
        });
        await AllowAsync($"127.0.0.1:{server.Port}");

        var result = await Sender.SendAsync(Spec($"{server.Url}/x"), CancellationToken.None);

        Assert.Equal(HttpTransportError.DestinationBlocked, result.Failure!.Error);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task A_redirect_to_a_non_http_scheme_is_blocked()
    {
        using var server = new LocalHttpServer((_, response) =>
        {
            response.StatusCode = 302;
            response.Headers["Location"] = "ftp://servidor/arquivo";
            response.Close();
            return Task.CompletedTask;
        });
        await AllowAsync($"127.0.0.1:{server.Port}");

        var result = await Sender.SendAsync(Spec($"{server.Url}/x"), CancellationToken.None);

        Assert.Equal(HttpTransportError.DestinationBlocked, result.Failure!.Error);
    }

    [Fact]
    public async Task A_hostname_that_resolves_to_loopback_is_blocked_unless_that_host_and_port_are_allowed()
    {
        using var server = new LocalHttpServer((_, response) => LocalHttpServer.Write(response, "ok"));

        // "localhost" resolve para 127.0.0.1 (e ::1): sem a allowlist, bloqueia mesmo sem IP na URL.
        var blocked = await Sender.SendAsync(Spec($"http://localhost:{server.Port}/x"), CancellationToken.None);
        Assert.Equal(HttpTransportError.DestinationBlocked, blocked.Failure!.Error);

        // Liberar só o IP não libera o nome, e a porta tem de ser a liberada.
        await AllowAsync($"127.0.0.1:{server.Port}");
        var byName = await Sender.SendAsync(Spec($"http://localhost:{server.Port}/x"), CancellationToken.None);
        Assert.Equal(HttpTransportError.DestinationBlocked, byName.Failure!.Error);

        await AllowAsync($"localhost:{server.Port}");
        var allowed = await Sender.SendAsync(Spec($"http://localhost:{server.Port}/x"), CancellationToken.None);
        Assert.Equal("ok", allowed.Response!.Body);

        var otherPort = await Sender.SendAsync(Spec($"http://127.0.0.1:{server.Port}/x"), CancellationToken.None);
        Assert.Equal(HttpTransportError.DestinationBlocked, otherPort.Failure!.Error);
    }

    [Fact]
    public async Task Removing_a_host_from_the_allowlist_blocks_it_again_right_away()
    {
        using var server = new LocalHttpServer((_, response) => LocalHttpServer.Write(response, "ok"));
        await AllowAsync($"127.0.0.1:{server.Port}");
        Assert.Equal("ok", (await Sender.SendAsync(Spec($"{server.Url}/x"), CancellationToken.None)).Response!.Body);

        await AllowAsync();

        Assert.Equal(HttpTransportError.DestinationBlocked, (await Sender.SendAsync(Spec($"{server.Url}/x"), CancellationToken.None)).Failure!.Error);
    }

    // ---------- 4.4 allowlist na API

    [Fact]
    public async Task The_allowlist_is_read_and_replaced_through_the_settings_api_and_normalised()
    {
        var empty = await _api.GetFromJsonAsync<JsonElement>("/api/v1/settings/http-hosts");
        Assert.Equal(0, empty.GetProperty("hosts").GetArrayLength());

        var saved = await _api.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = new[] { "Localhost:3000", "localhost:3000", "interno.local" } });
        saved.EnsureSuccessStatusCode();
        var hosts = (await _api.GetFromJsonAsync<JsonElement>("/api/v1/settings/http-hosts")).GetProperty("hosts").EnumerateArray().Select(h => h.GetString()).ToList();
        Assert.Equal(["localhost:3000", "interno.local"], hosts);
    }

    [Theory]
    [InlineData("http://x/y")]
    [InlineData("x/y")]
    [InlineData("*.interno.local")]
    [InlineData("host:99999")]
    public async Task An_entry_with_scheme_path_or_bad_port_is_rejected_with_400_and_nothing_is_saved(string entry)
    {
        await AllowAsync("ok.local");

        var response = await _api.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = new[] { "bom.local", entry } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var hosts = (await _api.GetFromJsonAsync<JsonElement>("/api/v1/settings/http-hosts")).GetProperty("hosts").EnumerateArray().Select(h => h.GetString());
        Assert.Equal(["ok.local"], hosts);
    }

    [Fact]
    public async Task Only_the_local_token_reaches_the_allowlist_and_a_settings_update_keeps_it()
    {
        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/settings/http-hosts")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = new[] { "x.local" } })).StatusCode);

        await AllowAsync("x.local");
        var update = await _api.PutAsJsonAsync("/api/v1/settings", SettingsApiTests.ValidSettings());
        update.EnsureSuccessStatusCode();

        var hosts = (await _api.GetFromJsonAsync<JsonElement>("/api/v1/settings/http-hosts")).GetProperty("hosts").EnumerateArray().Select(h => h.GetString());
        Assert.Equal(["x.local"], hosts);
    }
}
