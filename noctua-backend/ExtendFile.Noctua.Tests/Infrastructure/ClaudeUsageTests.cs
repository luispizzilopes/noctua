using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Infrastructure.Services.Git;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Uso do plano do Claude (evento de limites do stream-json) e perfil de git da máquina.</summary>
public class ClaudeUsageTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private const string FullEvent = """
        {"type":"rate_limit_event","rate_limit_info":{"status":"allowed_warning","resetsAt":1798020000,"rateLimitType":"seven_day","utilization":0.55,"isUsingOverage":false,"unifiedWindows":{"five_hour":{"utilization":0.12,"resetsAt":1797541800},"seven_day":{"utilization":0.55,"resetsAt":1798020000}}}}
        """;

    // ---------- parser

    [Fact]
    public void Parser_reads_both_windows_from_the_rate_limit_event()
    {
        var limit = Assert.IsType<ClaudeRateLimit>(Assert.Single(new StreamJsonParser().Parse(FullEvent)));

        Assert.Equal("allowed_warning", limit.Status);
        Assert.False(limit.IsUsingOverage);
        var five = limit.Windows.Single(w => w.Kind == "five_hour");
        var seven = limit.Windows.Single(w => w.Kind == "seven_day");
        Assert.Equal(0.12, five.Utilization);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1797541800).UtcDateTime, five.ResetsAtUtc);
        Assert.Equal(0.55, seven.Utilization);
    }

    [Fact]
    public void Parser_falls_back_to_the_single_top_level_window_and_clamps_utilization()
    {
        var line = """{"type":"rate_limit_event","rate_limit_info":{"status":"allowed","resetsAt":1797541800,"rateLimitType":"five_hour","utilization":1.7}}""";

        var limit = Assert.IsType<ClaudeRateLimit>(Assert.Single(new StreamJsonParser().Parse(line)));

        var window = Assert.Single(limit.Windows);
        Assert.Equal(("five_hour", 1.0), (window.Kind, window.Utilization));
    }

    [Theory]
    [InlineData("""{"type":"rate_limit_event"}""")]
    [InlineData("""{"type":"rate_limit_event","rate_limit_info":{"status":"allowed","resetsAt":1,"rateLimitType":"five_hour"}}""")]
    [InlineData("""{"type":"rate_limit_event","rate_limit_info":{"unifiedWindows":{"outra":{"utilization":0.1,"resetsAt":1}}}}""")]
    public void Parser_keeps_unusable_rate_limit_events_as_raw_instead_of_failing(string line)
        => Assert.IsType<ClaudeRaw>(Assert.Single(new StreamJsonParser().Parse(line)));

    // ---------- armazenamento

    private ClaudeUsageStore NewStore(FakeClock? clock = null) => new(new NoctuaPaths(_temp.Path), clock ?? new FakeClock());

    private static ClaudeRateLimit Limit(params ClaudeUsageWindow[] windows) => new(windows, "allowed", false);

    private static ClaudeUsageWindow Five(double utilization) => new("five_hour", utilization, new DateTime(2026, 12, 16, 5, 0, 0, DateTimeKind.Utc));

    private static ClaudeUsageWindow Seven(double utilization) => new("seven_day", utilization, new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc));

    [Fact]
    public void Store_starts_empty_and_keeps_the_latest_reading_with_its_time()
    {
        var clock = new FakeClock();
        var store = NewStore(clock);
        Assert.Null(store.Latest);

        store.Record(Limit(Five(0.1), Seven(0.4)));

        var latest = store.Latest!;
        Assert.Equal(0.1, latest.FiveHour!.Utilization);
        Assert.Equal(0.4, latest.SevenDay!.Utilization);
        Assert.Equal(clock.UtcNow, latest.CapturedAtUtc);
    }

    [Fact]
    public void Store_merges_partial_readings_keeping_the_window_that_did_not_come()
    {
        var store = NewStore();
        store.Record(Limit(Five(0.1), Seven(0.4)));

        store.Record(Limit(Five(0.3)));

        Assert.Equal(0.3, store.Latest!.FiveHour!.Utilization);
        Assert.Equal(0.4, store.Latest.SevenDay!.Utilization);
    }

    [Fact]
    public void Store_survives_a_restart_and_tolerates_a_corrupt_file()
    {
        NewStore().Record(Limit(Five(0.25), Seven(0.5)));

        Assert.Equal(0.5, NewStore().Latest!.SevenDay!.Utilization);

        File.WriteAllText(Path.Combine(_temp.Path, ClaudeUsageStore.FileName), "{ isto não é json");
        var recovered = NewStore();
        Assert.Null(recovered.Latest);
        recovered.Record(Limit(Five(0.2)));
        Assert.Equal(0.2, recovered.Latest!.FiveHour!.Utilization);
    }

    [Fact]
    public void Stored_file_has_only_percentages_and_times()
    {
        NewStore().Record(Limit(Five(0.25), Seven(0.5)));

        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(_temp.Path, ClaudeUsageStore.FileName)));
        var names = json.RootElement.EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(["capturedAtUtc", "fiveHour", "sevenDay"], names);
    }

    // ---------- perfil do git

    private GitCliService GitWith(string? config)
    {
        var file = _temp.Combine("gitconfig");
        File.WriteAllText(file, config ?? string.Empty);
        return new GitCliService("git", new Dictionary<string, string>
        {
            ["GIT_CONFIG_GLOBAL"] = file,
            ["GIT_CONFIG_NOSYSTEM"] = "1"
        });
    }

    [Fact]
    public async Task Git_profile_reads_name_and_email_from_the_machine_configuration()
    {
        var profile = await GitWith("[user]\n\tname = Ana Souza\n\temail = ana@exemplo.com\n").GetUserProfileAsync();

        Assert.Equal(("Ana Souza", "ana@exemplo.com"), (profile!.Name, profile.Email));
    }

    [Fact]
    public async Task Git_profile_works_with_only_one_of_the_two_and_is_null_when_none_is_set()
    {
        var onlyName = await GitWith("[user]\n\tname = Ana\n").GetUserProfileAsync();
        Assert.Equal(("Ana", (string?)null), (onlyName!.Name, onlyName.Email));

        Assert.Null(await GitWith(null).GetUserProfileAsync());
    }

    [Fact]
    public async Task Git_profile_is_null_when_git_is_not_installed()
        => Assert.Null(await new GitCliService("git-que-nao-existe-" + Guid.NewGuid().ToString("N")).GetUserProfileAsync());
}
