using System.Net;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.EnqueueDueRuns;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>"Próximas execuções" (RN-G02): as 5 seguintes de todos os gatilhos, no fuso certo.</summary>
public class NextOccurrencesTests : IAsyncLifetime
{
    private static DateTime U(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Utc);

    private RunEngineKit _kit = null!;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        await _kit.SetLimitsAsync();   // fuso da instância = UTC
        _kit.Clock.Set(U(16, 0));
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private static object Times(params string[] times) => new { schedule = new { type = "FixedTimes", times } };

    private async Task<JsonElement> NextAsync(Guid id) => await ReadAsync(await _kit.Client.GetAsync($"/api/v1/automations/{id}/next-occurrences"));

    private static List<DateTime> Instants(JsonElement response)
        => response.GetProperty("occurrences").EnumerateArray().Select(o => o.GetProperty("atUtc").GetDateTime().ToUniversalTime()).ToList();

    [Fact]
    public async Task Two_daily_times_come_back_interleaved_and_in_order_with_the_zone()
    {
        var id = await _kit.CreateAutomationAsync(triggers: [Times("01:00", "13:00")]);

        var next = await NextAsync(id);

        Assert.Equal([U(16, 1), U(16, 13), U(17, 1), U(17, 13), U(18, 1)], Instants(next));
        Assert.Equal("UTC", next.GetProperty("timeZoneId").GetString());
        Assert.All(next.GetProperty("occurrences").EnumerateArray(), o => Assert.Equal("UTC", o.GetProperty("timeZoneId").GetString()));
    }

    [Fact]
    public async Task Separate_triggers_are_merged_and_the_same_instant_is_not_repeated()
    {
        var id = await _kit.CreateAutomationAsync(triggers: [Times("01:00"), Times("01:00", "07:00"), Times("04:00")]);

        var instants = Instants(await NextAsync(id));

        Assert.Equal([U(16, 1), U(16, 4), U(16, 7), U(17, 1), U(17, 4)], instants);
    }

    [Fact]
    public async Task The_local_time_carries_the_offset_of_the_trigger_zone()
    {
        var saoPaulo = new { schedule = new { type = "FixedTimes", times = new[] { "01:00" } }, timeZoneId = "America/Sao_Paulo" };
        var id = await _kit.CreateAutomationAsync(triggers: [saoPaulo]);

        var first = (await NextAsync(id)).GetProperty("occurrences")[0];

        Assert.Equal(U(16, 4), first.GetProperty("atUtc").GetDateTime().ToUniversalTime());
        Assert.Equal("America/Sao_Paulo", first.GetProperty("timeZoneId").GetString());
        Assert.Equal(TimeSpan.FromHours(-3), DateTimeOffset.Parse(first.GetProperty("localAt").GetString()!).Offset);
        Assert.Equal(1, DateTimeOffset.Parse(first.GetProperty("localAt").GetString()!).Hour);
    }

    [Fact]
    public async Task A_trigger_that_reached_its_maximum_no_longer_counts()
    {
        var capped = new { schedule = new { type = "FixedTimes", times = new[] { "01:00" } }, maxRuns = 2 };
        var other = Times("12:00");
        var id = await _kit.CreateAutomationAsync(triggers: [capped, other]);

        await _kit.SendAsync(new EnqueueDueRunsCommand());
        _kit.Clock.Set(U(16, 1, 0).AddSeconds(10));
        await _kit.SendAsync(new EnqueueDueRunsCommand());
        _kit.Clock.Set(U(17, 1, 0).AddSeconds(10));
        await _kit.SendAsync(new EnqueueDueRunsCommand());

        var instants = Instants(await NextAsync(id));

        Assert.All(instants, i => Assert.Equal(12, i.Hour));   // só o gatilho de 12:00 sobrou
        Assert.Equal(5, instants.Count);
    }

    [Fact]
    public async Task The_validity_window_is_respected()
    {
        var windowed = new { schedule = new { type = "FixedTimes", times = new[] { "01:00" } }, startsAtUtc = U(18, 0), endsAtUtc = U(19, 12) };
        var id = await _kit.CreateAutomationAsync(triggers: [windowed]);

        Assert.Equal([U(18, 1), U(19, 1)], Instants(await NextAsync(id)));
    }

    [Fact]
    public async Task Manual_and_chained_triggers_have_none_and_a_rare_trigger_is_still_found()
    {
        var id = await _kit.CreateAutomationAsync(triggers: [new { schedule = new { type = "Manual" } }]);
        var yearly = await _kit.CreateAutomationAsync("Anual", triggers: [new { schedule = new { type = "Cron", cronExpression = "0 3 1 1 *" } }]);

        Assert.Empty(Instants(await NextAsync(id)));
        Assert.Equal([new DateTime(2027, 1, 1, 3, 0, 0, DateTimeKind.Utc), new DateTime(2028, 1, 1, 3, 0, 0, DateTimeKind.Utc)], Instants(await NextAsync(yearly)));
    }

    [Fact]
    public async Task An_unknown_automation_is_404()
    {
        var response = await _kit.Client.GetAsync($"/api/v1/automations/{Guid.NewGuid()}/next-occurrences");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public void The_route_is_documented_in_the_swagger_document()
    {
        var document = _kit.Factory.Services.GetService(typeof(Swashbuckle.AspNetCore.Swagger.ISwaggerProvider)) as Swashbuckle.AspNetCore.Swagger.ISwaggerProvider;

        var operation = document!.GetSwagger("v1").Paths["/api/v1/automations/{id}/next-occurrences"].Operations!.Values.Single();

        Assert.Contains("próximas 5", operation.Summary!);
    }
}
