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
        Assert.Equal(3, json.RootElement.GetProperty("formatVersion").GetInt32());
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
        var content = System.Text.Encoding.UTF8.GetBytes("""{"formatVersion":4,"automations":[{"name":"x","definition":{}}]}""");

        var response = await AnalyzeAsync(Client, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Atualize o Noctua", await response.Content.ReadAsStringAsync());
    }
}
