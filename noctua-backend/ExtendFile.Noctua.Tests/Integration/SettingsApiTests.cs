using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class SettingsApiTests
{
    private const string SettingsUrl = "/api/v1/settings";

    /// <summary>Documento de configurações válido; cada teste sobrescreve só o que quer provar.</summary>
    public static object ValidSettings(
        string timeZoneId = "America/Sao_Paulo",
        int minIntervalMinutes = 5,
        int maxConcurrentRuns = 2,
        int maxRetries = 3,
        int failuresToSuspend = 5,
        int maxItemsPerRepeat = 5,
        int maxRedoCount = 3,
        int approvalDeadlineHours = 24,
        int logDays = 90,
        int notificationDays = 30,
        bool quietEnabled = false,
        string quietStart = "23:00",
        string quietEnd = "07:00",
        bool digestEnabled = false,
        string digestTime = "08:00",
        string? destinationKind = null,
        Guid? destinationId = null) => new
    {
        timeZoneId,
        limits = new { minIntervalMinutes, maxConcurrentRuns, maxRetries, failuresToSuspend, maxItemsPerRepeat, maxRedoCount, approvalDeadlineHours },
        retention = new { logDays, notificationDays },
        quietHours = new { enabled = quietEnabled, start = quietStart, end = quietEnd },
        dailyDigest = new { enabled = digestEnabled, time = digestTime, destinationKind, destinationId }
    };

    private static string ExpectedInitialTimeZone()
        => InstanceSettings.IsValidTimeZone(TimeZoneInfo.Local.Id) ? TimeZoneInfo.Local.Id : "UTC";

    // ---------- valores padrão

    [Fact]
    public async Task Default_row_exists_right_after_the_migrations_run()
    {
        using var factory = new NoctuaWebApplicationFactory();
        _ = factory.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Set<InstanceSettings>().AsNoTracking().ToListAsync();

        var settings = Assert.Single(rows);
        Assert.Equal(InstanceSettings.SingletonId, settings.Id);
        Assert.Equal("UTC", settings.TimeZoneId);
        Assert.Equal(2, settings.Limits.MaxConcurrentRuns);
        Assert.Equal(90, settings.Retention.LogDays);
        Assert.Equal(new TimeOnly(23, 0), settings.QuietHours.Start);
        Assert.Null(settings.SetupCompletedAtUtc);
    }

    [Fact]
    public async Task New_instance_returns_every_default_value_and_the_operating_system_time_zone()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync(SettingsUrl);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        var root = json.RootElement;
        Assert.Equal(ExpectedInitialTimeZone(), root.GetProperty("timeZoneId").GetString());

        var limits = root.GetProperty("limits");
        Assert.Equal(5, limits.GetProperty("minIntervalMinutes").GetInt32());      // RN-G03
        Assert.Equal(2, limits.GetProperty("maxConcurrentRuns").GetInt32());       // RN-L01
        Assert.Equal(3, limits.GetProperty("maxRetries").GetInt32());              // RN-E06
        Assert.Equal(5, limits.GetProperty("failuresToSuspend").GetInt32());       // RN-E07
        Assert.Equal(5, limits.GetProperty("maxItemsPerRepeat").GetInt32());       // RN-S18
        Assert.Equal(3, limits.GetProperty("maxRedoCount").GetInt32());            // RN-S25
        Assert.Equal(24, limits.GetProperty("approvalDeadlineHours").GetInt32());  // RN-S09
        Assert.Equal(90, root.GetProperty("retention").GetProperty("logDays").GetInt32());           // RN-E11
        Assert.Equal(30, root.GetProperty("retention").GetProperty("notificationDays").GetInt32());  // RN-N05

        var quiet = root.GetProperty("quietHours");
        Assert.False(quiet.GetProperty("enabled").GetBoolean());
        Assert.Equal("23:00", quiet.GetProperty("start").GetString());
        Assert.Equal("07:00", quiet.GetProperty("end").GetString());

        var digest = root.GetProperty("dailyDigest");
        Assert.False(digest.GetProperty("enabled").GetBoolean());
        Assert.Equal("08:00", digest.GetProperty("time").GetString());
        Assert.Equal(JsonValueKind.Null, digest.GetProperty("destinationKind").ValueKind);
    }

    // ---------- edição e leitura em seguida (cache)

    [Fact]
    public async Task An_edit_is_read_back_immediately_even_though_reads_are_cached()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var destination = Guid.NewGuid();

        _ = await client.GetAsync(SettingsUrl);   // aquece o cache com os valores antigos

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(
            timeZoneId: "Europe/Lisbon", maxConcurrentRuns: 4, maxRetries: 0, approvalDeadlineHours: 720,
            logDays: 7, quietEnabled: true, quietStart: "22:30", quietEnd: "06:00",
            digestEnabled: true, digestTime: "09:15", destinationKind: "TodoList", destinationId: destination));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        using var read = await (await client.GetAsync(SettingsUrl)).ReadJsonAsync();
        var root = read.RootElement;
        Assert.Equal("Europe/Lisbon", root.GetProperty("timeZoneId").GetString());
        Assert.Equal(4, root.GetProperty("limits").GetProperty("maxConcurrentRuns").GetInt32());
        Assert.Equal(0, root.GetProperty("limits").GetProperty("maxRetries").GetInt32());
        Assert.Equal(720, root.GetProperty("limits").GetProperty("approvalDeadlineHours").GetInt32());
        Assert.Equal(7, root.GetProperty("retention").GetProperty("logDays").GetInt32());
        Assert.True(root.GetProperty("quietHours").GetProperty("enabled").GetBoolean());
        Assert.Equal("22:30", root.GetProperty("quietHours").GetProperty("start").GetString());
        Assert.Equal("09:15", root.GetProperty("dailyDigest").GetProperty("time").GetString());
        Assert.Equal("TodoList", root.GetProperty("dailyDigest").GetProperty("destinationKind").GetString());
        Assert.Equal(destination, root.GetProperty("dailyDigest").GetProperty("destinationId").GetGuid());

        using var status = await (await client.GetAsync("/api/v1/instance/status")).ReadJsonAsync();
        Assert.Equal("Europe/Lisbon", status.RootElement.GetProperty("timeZoneId").GetString());
    }

    [Fact]
    public async Task Update_response_already_carries_the_saved_values()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(maxConcurrentRuns: 6));

        using var json = await put.ReadJsonAsync();
        Assert.Equal(6, json.RootElement.GetProperty("limits").GetProperty("maxConcurrentRuns").GetInt32());
    }

    [Fact]
    public async Task Quiet_hours_may_cross_midnight()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(quietEnabled: true, quietStart: "23:00", quietEnd: "07:00"));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
    }

    // ---------- validação

    [Fact]
    public async Task Unknown_time_zone_returns_400_in_portuguese_and_keeps_the_previous_one()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await client.PutAsJsonAsync(SettingsUrl, ValidSettings(timeZoneId: "America/Sao_Paulo"));

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(timeZoneId: "America/Nao_Existe", maxConcurrentRuns: 9));

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        using var problem = await put.ReadJsonAsync();
        var message = problem.RootElement.GetProperty("errors").GetProperty("request.timeZoneId")[0].GetString();
        Assert.Contains("Fuso horário inválido", message);

        using var current = await (await client.GetAsync(SettingsUrl)).ReadJsonAsync();
        Assert.Equal("America/Sao_Paulo", current.RootElement.GetProperty("timeZoneId").GetString());
        Assert.Equal(2, current.RootElement.GetProperty("limits").GetProperty("maxConcurrentRuns").GetInt32());
    }

    [Fact]
    public async Task Concurrency_above_the_maximum_returns_400_stating_the_range()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(maxConcurrentRuns: 50));

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        using var problem = await put.ReadJsonAsync();
        var errors = problem.RootElement.GetProperty("errors");
        Assert.Equal("O número de execuções simultâneas deve estar entre 1 e 10.",
            errors.GetProperty("request.limits.maxConcurrentRuns")[0].GetString());
    }

    [Fact]
    public async Task Every_invalid_field_is_reported_at_once()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(
            timeZoneId: "Fuso/Ruim", minIntervalMinutes: 0, maxConcurrentRuns: 11, maxRetries: 11, failuresToSuspend: 0,
            maxItemsPerRepeat: 101, maxRedoCount: 11, approvalDeadlineHours: 721, logDays: 0, notificationDays: 0,
            quietEnabled: true, quietStart: "08:00", quietEnd: "08:00"));

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        using var problem = await put.ReadJsonAsync();
        var fields = problem.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToHashSet();
        Assert.Superset(new HashSet<string>
        {
            "request.timeZoneId",
            "request.limits.minIntervalMinutes", "request.limits.maxConcurrentRuns", "request.limits.maxRetries",
            "request.limits.failuresToSuspend", "request.limits.maxItemsPerRepeat", "request.limits.maxRedoCount",
            "request.limits.approvalDeadlineHours", "request.retention.logDays", "request.retention.notificationDays",
            "request.quietHours"
        }, fields);
    }

    [Fact]
    public async Task Digest_destination_needs_both_kind_and_id()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(digestEnabled: true, destinationKind: "Board", destinationId: null));

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"timeZoneId":"UTC"}""")]
    [InlineData("""{"timeZoneId":"UTC","limits":null,"retention":null,"quietHours":null,"dailyDigest":null}""")]
    public async Task Incomplete_documents_return_400_instead_of_failing(string body)
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var put = await client.PutAsync(SettingsUrl, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
    }

    [Fact]
    public async Task Malformed_time_returns_400()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var put = await client.PutAsJsonAsync(SettingsUrl, ValidSettings(quietEnabled: true, quietStart: "25:99"));

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
    }

    [Fact]
    public async Task Failed_validation_leaves_the_stored_settings_untouched()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await client.PutAsJsonAsync(SettingsUrl, ValidSettings(maxConcurrentRuns: 3));

        await client.PutAsJsonAsync(SettingsUrl, ValidSettings(maxConcurrentRuns: 50, logDays: 1));

        using var current = await (await client.GetAsync(SettingsUrl)).ReadJsonAsync();
        Assert.Equal(3, current.RootElement.GetProperty("limits").GetProperty("maxConcurrentRuns").GetInt32());
        Assert.Equal(90, current.RootElement.GetProperty("retention").GetProperty("logDays").GetInt32());
    }

    // ---------- status

    [Fact]
    public async Task Status_reports_version_data_folder_and_time_zone()
    {
        using var factory = new NoctuaWebApplicationFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/api/v1/instance/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("version").GetString()));
        Assert.Equal(factory.Services.GetRequiredService<NoctuaPaths>().Root, json.RootElement.GetProperty("dataFolder").GetString());
        Assert.Equal(ExpectedInitialTimeZone(), json.RootElement.GetProperty("timeZoneId").GetString());
    }
}

public class SettingsAuthorNameApiTests : IDisposable
{
    private const string SettingsUrl = "/api/v1/settings";

    private readonly NoctuaWebApplicationFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static object WithAuthor(string? authorName)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(SettingsApiTests.ValidSettings()));
        var document = json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone());
        document["authorName"] = authorName;
        return document;
    }

    [Fact]
    public async Task Author_name_is_empty_by_default_saved_trimmed_and_cleared_when_omitted()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        using var initial = await (await client.GetAsync(SettingsUrl)).ReadJsonAsync();
        Assert.Equal(JsonValueKind.Null, initial.RootElement.GetProperty("authorName").ValueKind);

        var saved = await client.PutAsJsonAsync(SettingsUrl, WithAuthor("  Luis  "));
        using var savedJson = await saved.ReadJsonAsync();
        Assert.Equal("Luis", savedJson.RootElement.GetProperty("authorName").GetString());
        using var reloaded = await (await client.GetAsync(SettingsUrl)).ReadJsonAsync();
        Assert.Equal("Luis", reloaded.RootElement.GetProperty("authorName").GetString());

        // Documento completo: sem o campo, o nome não é mantido.
        await client.PutAsJsonAsync(SettingsUrl, SettingsApiTests.ValidSettings());
        using var cleared = await (await client.GetAsync(SettingsUrl)).ReadJsonAsync();
        Assert.Equal(JsonValueKind.Null, cleared.RootElement.GetProperty("authorName").ValueKind);
    }

    [Fact]
    public async Task Author_name_above_the_limit_is_400()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync(SettingsUrl, WithAuthor(new string('a', 101)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
