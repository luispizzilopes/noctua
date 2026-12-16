using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Montagem de instâncias de teste para exportação e importação, pela API.</summary>
public sealed class PortabilityTestKit : IDisposable
{
    public const string AutomationsUrl = "/api/v1/automations";

    private readonly List<IDisposable> _disposables = new();

    public TempDirectory Temp { get; } = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        Temp.Dispose();
    }

    /// <summary>Instância nova (banco e pasta de dados próprios), com o CLI falso para a ativação passar.</summary>
    public NoctuaWebApplicationFactory NewInstance()
    {
        var fake = FakeClaude.Create(Temp);
        var factory = new NoctuaWebApplicationFactory { ConfigureServices = services => services.AddSingleton(ClaudeTestKit.Settings(fake.ScriptPath)) };
        _disposables.Add(factory);
        return factory;
    }

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.Clone();
    }

    public async Task<(Guid Id, string Path)> CreateFolderWorkspaceAsync(HttpClient client, string name, bool repository = false)
    {
        var folder = Temp.Combine("ws-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(folder);
        if (repository)
            GitTestHelper.InitRepository(folder);

        var created = await ReadAsync(await client.PostAsJsonAsync("/api/v1/workspaces", new { name, path = folder }));
        return (created.GetProperty("id").GetGuid(), created.GetProperty("path").GetString()!);
    }

    public static async Task<(Guid BoardId, Guid[] ColumnIds)> CreateBoardAsync(HttpClient client, string name, string[]? columns = null)
    {
        var board = await ReadAsync(await client.PostAsJsonAsync("/api/v1/boards", new { name, columns }));
        return (board.GetProperty("id").GetGuid(), board.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ToArray());
    }

    public static async Task<Guid> ProfileIdAsync(HttpClient client, string name)
    {
        var page = await ReadAsync(await client.GetAsync("/api/v1/model-profiles"));
        return page.GetProperty("items").EnumerateArray().Single(p => p.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
    }

    public static async Task<HttpResponseMessage> ExportAsync(HttpClient client, object body)
        => await client.PostAsJsonAsync("/api/v1/portability/export", body);

    public const string AnalyzeUrl = "/api/v1/portability/import/analyze";
    public const string ConfirmUrl = "/api/v1/portability/import/confirm";

    public static byte[] Fixture(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Portability", name));

    public static string HashOf(byte[] content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static ByteArrayContent FilePart(byte[] content)
    {
        var part = new ByteArrayContent(content);
        part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        return part;
    }

    public static async Task<HttpResponseMessage> AnalyzeAsync(HttpClient client, byte[] content)
    {
        using var form = new MultipartFormDataContent { { FilePart(content), "file", "pacote.noctua.json" } };
        return await client.PostAsync(AnalyzeUrl, form);
    }

    /// <param name="decisions">Lista de { kind, name, action, newName }.</param>
    public static async Task<HttpResponseMessage> ConfirmAsync(HttpClient client, byte[] content, string? hash = null, object[]? decisions = null)
    {
        using var form = new MultipartFormDataContent
        {
            { FilePart(content), "file", "pacote.noctua.json" },
            { new StringContent(hash ?? HashOf(content)), "analysisHash" }
        };
        if (decisions is not null)
            form.Add(new StringContent(JsonSerializer.Serialize(decisions, AutomationJson.Options)), "decisions");
        return await client.PostAsync(ConfirmUrl, form);
    }

    public static async Task<JsonElement[]> ItemsAsync(HttpClient client, string url)
    {
        var page = await ReadAsync(await client.GetAsync(url));
        return page.GetProperty("items").EnumerateArray().Select(i => i.Clone()).ToArray();
    }

    public static async Task<IReadOnlyDictionary<string, string>> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => string.Join(" | ", p.Value.EnumerateArray().Select(v => v.GetString())));
    }
}
