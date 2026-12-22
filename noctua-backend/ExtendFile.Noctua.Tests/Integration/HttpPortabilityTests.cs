using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.PortabilityTestKit;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>A definição da etapa HTTP viajando por exportação e importação, sem valores de segredo (RN-H11, RN-H15).</summary>
public class HttpPortabilityTests : IAsyncLifetime
{
    private const string SecretValue = "valor-do-token-que-nunca-viaja-9Zq";

    private RunEngineKit _kit = null!;
    private HttpClient Client => _kit.Client;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await _kit.SetLimitsAsync();
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private static Dictionary<string, object?> HttpStep(string key, string url, object[]? headers = null, object? body = null, string? to = null)
    {
        var step = Step(key, instruction: "", type: "Http", to: to);
        step["http"] = new
        {
            method = "Post", url, headers = headers ?? [], query = new[] { new { name = "tema", value = "{segredos.API_TOKEN}" } }, body, acceptedStatuses = new[] { 200, 201 }
        };
        return step;
    }

    private async Task SecretAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/v1/secrets", new { name = "API_TOKEN", value = SecretValue });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private async Task<Guid> OriginAsync(string url = "https://api.exemplo.com/deploy")
    {
        await SecretAsync(Client);
        var step = HttpStep("deploy", url,
            [new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" }], new { kind = "Json", text = """{"a":1}""" });
        return await _kit.CreateAutomationAsync("Origem", steps: [step], activate: false);
    }

    [Fact]
    public async Task Export_carries_the_request_with_secret_references_by_name_and_never_the_value()
    {
        var id = await OriginAsync();

        var response = await ExportAsync(Client, new { automationIds = new[] { id } });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);

        Assert.DoesNotContain(SecretValue, text);
        using var json = JsonDocument.Parse(text);
        Assert.Equal(5, json.RootElement.GetProperty("formatVersion").GetInt32());
        var automation = json.RootElement.GetProperty("automations")[0];
        var http = automation.GetProperty("definition").GetProperty("steps")[0].GetProperty("http");
        Assert.Equal("Post", http.GetProperty("method").GetString());
        Assert.Equal("https://api.exemplo.com/deploy", http.GetProperty("url").GetString());
        Assert.Equal("Bearer {segredos.API_TOKEN}", http.GetProperty("headers")[0].GetProperty("value").GetString());
        Assert.Equal("{segredos.API_TOKEN}", http.GetProperty("query")[0].GetProperty("value").GetString());
        Assert.Equal("""{"a":1}""", http.GetProperty("body").GetProperty("text").GetString());

        // O segredo citado só em header e query entra como pendência da automação.
        var pendency = automation.GetProperty("pendencies").EnumerateArray().Single(p => p.GetProperty("kind").GetString() == "Secret");
        Assert.Equal("API_TOKEN", pendency.GetProperty("key").GetString());
    }

    [Fact]
    public async Task Round_trip_in_the_same_instance_keeps_the_request_intact()
    {
        var id = await OriginAsync();
        var file = await (await ExportAsync(Client, new { automationIds = new[] { id } })).Content.ReadAsByteArrayAsync();

        var imported = await ReadAsync(await ConfirmAsync(Client, file,
            decisions: [new { kind = "Automation", name = "Origem", action = "Copy", newName = "Copia" }]));

        var copy = await _kit.GetAutomationAsync(imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid());
        var http = copy.GetProperty("definition").GetProperty("steps")[0].GetProperty("http");
        Assert.Equal("https://api.exemplo.com/deploy", http.GetProperty("url").GetString());
        Assert.Equal("Authorization", http.GetProperty("headers")[0].GetProperty("name").GetString());
        Assert.Equal([200, 201], http.GetProperty("acceptedStatuses").EnumerateArray().Select(s => s.GetInt32()));
    }

    [Fact]
    public async Task Importing_without_the_secret_enters_as_a_draft_and_blocks_only_the_activation()
    {
        var id = await OriginAsync();
        var file = await (await ExportAsync(Client, new { automationIds = new[] { id } })).Content.ReadAsByteArrayAsync();

        using var other = await CreateAsync();
        await other.SetLimitsAsync();
        var analysis = await ReadAsync(await AnalyzeAsync(other.Client, file));
        Assert.Contains("API_TOKEN", analysis.ToString());
        Assert.Contains("https://api.exemplo.com/deploy", analysis.ToString());   // a revisão mostra a requisição inteira

        var imported = await ReadAsync(await ConfirmAsync(other.Client, file));
        var created = imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid();
        Assert.Equal("Draft", (await other.GetAutomationAsync(created)).GetProperty("status").GetString());

        var blocked = await other.Client.PostAsync($"/api/v1/automations/{created}/activate", null);
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Contains("API_TOKEN", await blocked.Content.ReadAsStringAsync());

        // Com o segredo cadastrado e a pendência resolvida, o que sobra (destino, gatilho…) é da automação, não do segredo.
        await SecretAsync(other.Client);
        var detail = await other.GetAutomationAsync(created);
        var pendency = detail.GetProperty("pendencies").EnumerateArray().Single(p => p.GetProperty("kind").GetString() == "Secret");
        await ReadAsync(await other.Client.PostAsync(
            $"/api/v1/automations/{created}/pendencies/{pendency.GetProperty("id").GetGuid()}/resolve", null));
        var again = await other.Client.PostAsync($"/api/v1/automations/{created}/activate", null);
        Assert.DoesNotContain("API_TOKEN", await again.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_host_outside_the_allowlist_is_warned_and_the_import_never_changes_the_allowlist()
    {
        var id = await OriginAsync("http://localhost:9000/health");
        var file = await (await ExportAsync(Client, new { automationIds = new[] { id } })).Content.ReadAsByteArrayAsync();

        using var other = await CreateAsync();
        await other.SetLimitsAsync();
        var analysis = await ReadAsync(await AnalyzeAsync(other.Client, file));
        var warnings = string.Join(" | ", analysis.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()));
        Assert.Contains("localhost:9000", warnings);
        Assert.Contains("não está na lista de hosts permitidos", warnings);

        var imported = await ReadAsync(await ConfirmAsync(other.Client, file));
        Assert.Single(imported.GetProperty("createdAutomations").EnumerateArray());

        var hosts = await ReadAsync(await other.Client.GetAsync("/api/v1/settings/http-hosts"));
        Assert.Equal(0, hosts.GetProperty("hosts").GetArrayLength());

        // Liberado na instância, o aviso some.
        await other.Client.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = new[] { "localhost:9000" } });
        var again = await ReadAsync(await AnalyzeAsync(other.Client, file));
        Assert.DoesNotContain("localhost:9000", string.Join(" ", again.GetProperty("warnings").EnumerateArray().Select(w => w.GetString())));
    }

    [Fact]
    public async Task An_older_instance_format_version_message_applies_to_files_newer_than_it_can_read()
    {
        var content = System.Text.Encoding.UTF8.GetBytes("""{"formatVersion":6,"automations":[{"name":"x","definition":{}}]}""");

        var response = await AnalyzeAsync(Client, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Atualize o Noctua", await response.Content.ReadAsStringAsync());
    }

    // ---------- polling (RN-H28): a definição inteira viaja, sem histórico e sem valores de segredo

    [Fact]
    public async Task A_polling_definition_round_trips_through_export_and_import_with_the_same_conditions_and_limits()
    {
        await SecretAsync(Client);
        var step = Step("espera", instruction: "", type: "HttpPolling");
        step["polling"] = new
        {
            initial = new { method = "Post", url = "https://api.exemplo.com/jobs", headers = new object[] { new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" } }, query = Array.Empty<object>() },
            poll = new { method = "Get", url = "https://api.exemplo.com/jobs/{requisicao.corpo.id}", headers = Array.Empty<object>(), query = Array.Empty<object>() },
            success = new object[] { new { kind = "Field", field = "corpo.status", @operator = "Equals", value = "done" } },
            failure = new object[] { new { kind = "Field", field = "corpo.status", @operator = "Equals", value = "failed" } },
            intervalSeconds = 15, backoff = "Exponential", deadlineMinutes = 90, maxAttempts = 40, maxConsecutiveFailures = 3, onExpire = "Continue"
        };
        var id = await _kit.CreateAutomationAsync("Origem", steps: [step], activate: false);
        var response = await ExportAsync(Client, new { automationIds = new[] { id } });
        var file = await response.Content.ReadAsByteArrayAsync();
        Assert.DoesNotContain(SecretValue, Encoding.UTF8.GetString(file));

        var imported = await ReadAsync(await ConfirmAsync(Client, file,
            decisions: [new { kind = "Automation", name = "Origem", action = "Copy", newName = "Copia" }]));

        var copy = await _kit.GetAutomationAsync(imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid());
        var polling = copy.GetProperty("definition").GetProperty("steps")[0].GetProperty("polling");
        Assert.Equal("https://api.exemplo.com/jobs", polling.GetProperty("initial").GetProperty("url").GetString());
        Assert.Equal("Bearer {segredos.API_TOKEN}", polling.GetProperty("initial").GetProperty("headers")[0].GetProperty("value").GetString());
        Assert.Equal("https://api.exemplo.com/jobs/{requisicao.corpo.id}", polling.GetProperty("poll").GetProperty("url").GetString());
        Assert.Equal("done", polling.GetProperty("success")[0].GetProperty("value").GetString());
        Assert.Equal("failed", polling.GetProperty("failure")[0].GetProperty("value").GetString());
        Assert.Equal(15, polling.GetProperty("intervalSeconds").GetInt32());
        Assert.Equal(90, polling.GetProperty("deadlineMinutes").GetInt32());
        Assert.Equal(40, polling.GetProperty("maxAttempts").GetInt32());
        Assert.Equal(3, polling.GetProperty("maxConsecutiveFailures").GetInt32());
        Assert.Equal("Exponential", polling.GetProperty("backoff").GetString());
        Assert.Equal("Continue", polling.GetProperty("onExpire").GetString());
    }

    // ---------- callback (RN-H29, RN-H35, RN-H37): a definição inteira viaja, sem token, sem hash, sem URL pública e sem valor de segredo

    private static Dictionary<string, object?> CallbackStep()
    {
        var step = Step("espera", instruction: "", type: "HttpCallback");
        step["callback"] = new
        {
            request = new
            {
                method = "Post", url = "https://api.exemplo.com/jobs",
                headers = new object[] { new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" } }, query = Array.Empty<object>(),
                body = new { kind = "Json", text = """{"cb":"{callback.url}"}""" }
            },
            deadlineMinutes = 90, onExpire = "Continue", maxExtensions = 4,
            failure = new object[] { new { kind = "Field", field = "corpo.status", @operator = "Equals", value = "failed" } },
            sender = new { kind = "HmacSha256", header = "X-Signature", secretName = "ASSINATURA" },
            storeBody = true
        };
        return step;
    }

    [Fact]
    public async Task A_callback_definition_round_trips_without_token_hash_public_url_or_secret_values()
    {
        await SecretAsync(Client);
        (await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "ASSINATURA", value = SecretValue + "-assinatura" })).EnsureSuccessStatusCode();
        (await Client.PutAsJsonAsync("/api/v1/settings/callback", new
        {
            publicBaseUrl = "https://abc.ngrok.app", maxBodyBytes = 1048576, maxPerTokenPerMinute = 10, maxPerOriginPerMinute = 60,
            defaultDeadlineMinutes = 1440, maxDeadlineMinutes = 43200
        })).EnsureSuccessStatusCode();
        var id = await _kit.CreateAutomationAsync("Origem", steps: [CallbackStep()], activate: false);

        var response = await ExportAsync(Client, new { automationIds = new[] { id } });
        var file = await response.Content.ReadAsByteArrayAsync();
        var text = Encoding.UTF8.GetString(file);
        Assert.DoesNotContain(SecretValue, text);
        Assert.DoesNotContain("ngrok", text);
        Assert.DoesNotContain("tokenHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("/api/v1/callbacks/", text);
        Assert.Equal(5, JsonDocument.Parse(file).RootElement.GetProperty("formatVersion").GetInt32());

        var imported = await ReadAsync(await ConfirmAsync(Client, file,
            decisions: [new { kind = "Automation", name = "Origem", action = "Copy", newName = "Copia" }]));

        var copy = await _kit.GetAutomationAsync(imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid());
        var callback = copy.GetProperty("definition").GetProperty("steps")[0].GetProperty("callback");
        Assert.Equal("https://api.exemplo.com/jobs", callback.GetProperty("request").GetProperty("url").GetString());
        Assert.Equal("Bearer {segredos.API_TOKEN}", callback.GetProperty("request").GetProperty("headers")[0].GetProperty("value").GetString());
        Assert.Equal(90, callback.GetProperty("deadlineMinutes").GetInt32());
        Assert.Equal("Continue", callback.GetProperty("onExpire").GetString());
        Assert.Equal(4, callback.GetProperty("maxExtensions").GetInt32());
        Assert.Equal("failed", callback.GetProperty("failure")[0].GetProperty("value").GetString());
        Assert.Equal("ASSINATURA", callback.GetProperty("sender").GetProperty("secretName").GetString());
        Assert.Equal("HmacSha256", callback.GetProperty("sender").GetProperty("kind").GetString());
        Assert.True(callback.GetProperty("storeBody").GetBoolean());
    }

    [Fact]
    public async Task Importing_without_the_sender_secret_leaves_a_pendency_and_blocks_only_the_activation()
    {
        await SecretAsync(Client);
        (await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "ASSINATURA", value = "x-assinatura" })).EnsureSuccessStatusCode();
        var id = await _kit.CreateAutomationAsync("Origem", steps: [CallbackStep()], activate: false);
        var file = await (await ExportAsync(Client, new { automationIds = new[] { id } })).Content.ReadAsByteArrayAsync();

        using var other = await CreateAsync();
        await other.SetLimitsAsync();
        var analysis = await ReadAsync(await AnalyzeAsync(other.Client, file));
        Assert.Contains("ASSINATURA", analysis.ToString());
        Assert.Contains("API_TOKEN", analysis.ToString());

        var imported = await ReadAsync(await ConfirmAsync(other.Client, file));
        var created = imported.GetProperty("createdAutomations")[0].GetProperty("id").GetGuid();
        Assert.Equal("Draft", (await other.GetAutomationAsync(created)).GetProperty("status").GetString());

        var blocked = await other.Client.PostAsync($"/api/v1/automations/{created}/activate", null);
        Assert.Equal(HttpStatusCode.BadRequest, blocked.StatusCode);
        Assert.Contains("ASSINATURA", await blocked.Content.ReadAsStringAsync());

        // Nenhuma espera nasce da importação.
        Assert.Equal(0, (await ReadAsync(await other.Client.GetAsync("/api/v1/runs?pageSize=10"))).GetProperty("items").GetArrayLength());
    }
}
