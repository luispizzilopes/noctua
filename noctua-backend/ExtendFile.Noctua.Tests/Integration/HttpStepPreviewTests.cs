using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>"Testar requisição": envia com dados de exemplo, sem salvar e sem criar execução (RN-H14).</summary>
public class HttpStepPreviewTests : IAsyncLifetime
{
    private const string Url = "/api/v1/http-steps/preview";
    private const string Secret = "token-secreto-da-previa-4Rt";

    private readonly NoctuaWebApplicationFactory _factory = new();
    private HttpClient _api = null!;

    public async Task InitializeAsync() => _api = await _factory.CreateAuthenticatedClientAsync();

    public Task DisposeAsync()
    {
        _api.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    private static object Http(string method, string url, object[]? headers = null, object[]? query = null, object? body = null, int timeoutSeconds = 30)
        => new { method, url, headers = headers ?? [], query = query ?? [], body, timeoutSeconds };

    private async Task AllowAsync(LocalHttpServer server)
        => (await _api.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = new[] { $"127.0.0.1:{server.Port}" } })).EnsureSuccessStatusCode();

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<int> RunCountAsync()
        => (await ReadAsync(await _api.GetAsync("/api/v1/runs"))).GetProperty("items").GetArrayLength();

    [Fact]
    public async Task A_get_shows_the_masked_request_and_the_response_without_creating_a_run()
    {
        await _api.PostAsJsonAsync("/api/v1/secrets", new { name = "API_TOKEN", value = Secret });
        using var server = new LocalHttpServer(async (_, response) =>
        {
            response.StatusCode = 200;
            response.ContentType = "application/json";
            response.Headers["Set-Cookie"] = "sessao=xyz";
            await LocalHttpServer.Write(response, $$"""{"eco":"{{Secret}}","ok":true}""");
        });
        await AllowAsync(server);

        var result = await ReadAsync(await _api.PostAsJsonAsync(Url, new
        {
            http = Http("Get", $"{server.Url}/estado/{{id}}",
                [new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" }, new { name = "X-Api-Key", value = "abc123" }],
                [new { name = "t", value = "{segredos.API_TOKEN}" }]),
            variables = new Dictionary<string, string> { ["id"] = "7" }
        }));

        Assert.Equal(JsonValueKind.Null, result.GetProperty("failure").ValueKind);
        var request = result.GetProperty("request");
        Assert.Equal("GET", request.GetProperty("method").GetString());
        Assert.Equal($"{server.Url}/estado/7?t=••••", request.GetProperty("url").GetString());
        var headers = request.GetProperty("headers").EnumerateArray().ToDictionary(h => h.GetProperty("name").GetString()!, h => h.GetProperty("value").GetString()!);
        Assert.Equal("Bearer ••••", headers["Authorization"]);
        Assert.Equal("••••", headers["X-Api-Key"]);

        var response = result.GetProperty("response");
        Assert.Equal(200, response.GetProperty("status").GetInt32());
        Assert.True(response.GetProperty("accepted").GetBoolean());
        Assert.Contains("••••", response.GetProperty("body").GetString());
        Assert.DoesNotContain(Secret, result.GetRawText());
        Assert.Contains(response.GetProperty("headers").EnumerateArray(), h => h.GetProperty("name").GetString() == "Set-Cookie" && h.GetProperty("value").GetString() == "••••");

        // O servidor recebeu o valor real; a prévia não deixou rastro de execução.
        Assert.Equal(Secret, Assert.Single(server.Requests).Headers["Authorization"].Replace("Bearer ", ""));
        Assert.Equal(0, await RunCountAsync());
    }

    [Fact]
    public async Task A_post_needs_an_explicit_confirmation_and_sends_nothing_without_it()
    {
        using var server = LocalHttpServer.Json(201, """{"id":"42"}""");
        await AllowAsync(server);
        var http = Http("Post", $"{server.Url}/jobs", body: new { kind = "Json", text = """{"a":1}""" });

        var refused = await _api.PostAsJsonAsync(Url, new { http });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var message = await refused.Content.ReadAsStringAsync();
        Assert.Contains("POST", message);
        Assert.Contains($"127.0.0.1:{server.Port}", message);
        Assert.Empty(server.Requests);

        var sent = await ReadAsync(await _api.PostAsJsonAsync(Url, new { http, confirmed = true }));
        Assert.Equal(201, sent.GetProperty("response").GetProperty("status").GetInt32());
        Assert.Equal("""{"a":1}""", Assert.Single(server.Requests).Body);
    }

    [Fact]
    public async Task Sample_step_outputs_resolve_the_markers_and_unknown_ones_fail_without_sending()
    {
        using var server = LocalHttpServer.Json(200, "{}");
        await AllowAsync(server);

        var resolved = await ReadAsync(await _api.PostAsJsonAsync(Url, new
        {
            http = Http("Get", $"{server.Url}/jobs/{{etapas.criar.corpo.id}}"),
            steps = new Dictionary<string, object> { ["criar"] = new { corpo = new { id = "42" } } }
        }));
        Assert.Equal($"{server.Url}/jobs/42", resolved.GetProperty("request").GetProperty("url").GetString());

        var missing = await ReadAsync(await _api.PostAsJsonAsync(Url, new { http = Http("Get", $"{server.Url}/jobs/{{etapas.outra.corpo.id}}") }));
        Assert.Equal("Configuration", missing.GetProperty("failure").GetProperty("kind").GetString());
        Assert.Contains("outra", missing.GetProperty("failure").GetProperty("message").GetString());
        Assert.Single(server.Requests);
    }

    [Theory]
    [InlineData("http://10.0.0.5/")]
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    [InlineData("http://127.0.0.1:15000/api/v1/instance/token/rotate")]
    public async Task A_blocked_destination_fails_with_the_same_message_as_the_step(string url)
    {
        var result = await ReadAsync(await _api.PostAsJsonAsync(Url, new { http = Http("Get", url) }));

        Assert.Equal(JsonValueKind.Null, result.GetProperty("response").ValueKind);
        Assert.Equal("Configuration", result.GetProperty("failure").GetProperty("kind").GetString());
        Assert.Contains("não é permitido", result.GetProperty("failure").GetProperty("message").GetString());
    }

    [Fact]
    public async Task The_same_limits_apply_a_status_outside_the_criterion_is_flagged_and_a_slow_server_times_out()
    {
        using var refusing = LocalHttpServer.Json(403, "{}");
        using var slow = new LocalHttpServer(async (_, response) =>
        {
            await Task.Delay(3000);
            await LocalHttpServer.Write(response, "tarde");
        });
        (await _api.PutAsJsonAsync("/api/v1/settings/http-hosts",
            new { hosts = new[] { $"127.0.0.1:{refusing.Port}", $"127.0.0.1:{slow.Port}" } })).EnsureSuccessStatusCode();

        var forbidden = await ReadAsync(await _api.PostAsJsonAsync(Url, new { http = Http("Get", $"{refusing.Url}/x") }));
        Assert.False(forbidden.GetProperty("response").GetProperty("accepted").GetBoolean());

        var timedOut = await ReadAsync(await _api.PostAsJsonAsync(Url, new { http = Http("Get", $"{slow.Url}/x", timeoutSeconds: 1) }));
        Assert.Equal("Temporary", timedOut.GetProperty("failure").GetProperty("kind").GetString());
    }

    [Fact]
    public async Task Structural_errors_are_400_and_the_token_is_required()
    {
        var bad = await _api.PostAsJsonAsync(Url, new { http = Http("Get", "file:///etc/passwd") });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("http e https", await bad.Content.ReadAsStringAsync());

        var noUrl = await _api.PostAsJsonAsync(Url, new { http = Http("Get", "") });
        Assert.Equal(HttpStatusCode.BadRequest, noUrl.StatusCode);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Url, new { http = Http("Get", "https://x.com") })).StatusCode);
    }
}
