using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class ClaudeEnvironmentProbeTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private ClaudeEnvironmentProbe Probe(ClaudeCodeSettings settings, FakeClock? clock = null)
        => new(settings, clock ?? new FakeClock());

    private ClaudeCodeSettings Settings(FakeClaude fake, string? apiKey = null)
        => ClaudeTestKit.Settings(fake.ScriptPath, name => name == "ANTHROPIC_API_KEY" ? apiKey : null);

    [Fact]
    public async Task Installed_and_logged_in_is_ready_with_the_account_access()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp);

        var status = await Probe(Settings(fake)).GetStatusAsync();

        Assert.True(status.Installed);
        Assert.Equal("2.1.287", status.Version);
        Assert.Equal(ClaudeAccessMode.Account, status.AccessMode);
        Assert.True(status.Ready);
        Assert.Null(status.Message);
    }

    [Fact]
    public async Task An_api_key_in_the_environment_means_api_key_access_and_the_key_is_never_exposed()
    {
        if (!FakeClaude.IsSupported) return;
        const string key = "sk-ant-api03-CHAVE-SECRETA-123";
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { AuthStatusFixture = null });   // nem precisaria do `auth status`

        var status = await Probe(Settings(fake, key)).GetStatusAsync();

        Assert.Equal(ClaudeAccessMode.ApiKey, status.AccessMode);
        Assert.True(status.Ready);
        Assert.Contains("ANTHROPIC_API_KEY", status.Message);   // diz QUAL variável, nunca o valor
        Assert.DoesNotContain(key, JsonSerializer.Serialize(status));
        Assert.DoesNotContain("CHAVE-SECRETA", status.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_api_key_variable_counts_as_no_key(string blank)
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp);

        var status = await Probe(Settings(fake, blank)).GetStatusAsync();

        Assert.Equal(ClaudeAccessMode.Account, status.AccessMode);
    }

    [Fact]
    public async Task Not_logged_in_is_not_ready_and_tells_the_user_how_to_log_in()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { AuthStatusFixture = "auth-status-deslogado.json" });

        var status = await Probe(Settings(fake)).GetStatusAsync();

        Assert.True(status.Installed);
        Assert.False(status.Ready);
        Assert.Contains("rode `claude`", status.Message);
    }

    [Fact]
    public async Task An_older_cli_without_auth_status_is_assumed_ready_with_an_explanatory_note()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { AuthStatusFixture = null });

        var status = await Probe(Settings(fake)).GetStatusAsync();

        Assert.True(status.Ready);
        Assert.Contains("Não foi possível confirmar o login", status.Message);
    }

    [Fact]
    public async Task Only_the_logged_in_flag_is_read_from_auth_status_nothing_personal_leaks()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp);   // a fixture traz e-mail, organização e plano FALSOS

        var status = await Probe(Settings(fake)).GetStatusAsync();

        var everything = JsonSerializer.Serialize(status) + status;
        foreach (var personal in new[] { "pessoa@exemplo.com", "org-0000", "Org Exemplo", "max", "firstParty", "claude.ai" })
            Assert.DoesNotContain(personal, everything);
    }

    [Fact]
    public async Task A_missing_cli_is_reported_as_not_installed_with_the_install_instruction()
    {
        var settings = ClaudeTestKit.Settings(_temp.Combine("claude-que-nao-existe"));

        var status = await Probe(settings).GetStatusAsync();

        Assert.False(status.Installed);
        Assert.False(status.Ready);
        Assert.Null(status.Version);
        Assert.Equal(ClaudeEnvironmentProbe.InstallHint, status.Message);
        Assert.Contains("PATH", status.Message);
    }

    [Fact]
    public async Task A_missing_cli_still_reports_the_access_mode_deduced_from_the_environment()
    {
        var settings = ClaudeTestKit.Settings(_temp.Combine("claude-que-nao-existe"), _ => "uma-chave");

        var status = await Probe(settings).GetStatusAsync();

        Assert.Equal(ClaudeAccessMode.ApiKey, status.AccessMode);
        Assert.False(status.Ready);
    }

    [Fact]
    public async Task A_cli_whose_version_command_fails_is_installed_but_not_ready()
    {
        if (!File.Exists("/usr/bin/false")) return;

        var status = await Probe(ClaudeTestKit.Settings("/usr/bin/false")).GetStatusAsync();

        Assert.True(status.Installed);
        Assert.False(status.Ready);
        Assert.Contains("claude --version", status.Message);
    }

    [Fact]
    public async Task The_status_is_cached_for_a_while_so_a_busy_interface_does_not_spawn_processes_all_the_time()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp);
        var clock = new FakeClock();
        var probe = Probe(Settings(fake), clock);

        var first = await probe.GetStatusAsync();
        File.Delete(fake.ScriptPath);                        // o CLI some...
        var cached = await probe.GetStatusAsync();           // ...mas a resposta vem do cache
        clock.Advance(TimeSpan.FromSeconds(31));
        var refreshed = await probe.GetStatusAsync();        // passou do prazo: confere de novo

        Assert.True(first.Installed);
        Assert.Equal(first, cached);
        Assert.False(refreshed.Installed);
    }

    [Fact]
    public async Task Concurrent_callers_share_one_probe()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp);
        var probe = Probe(Settings(fake));

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => probe.GetStatusAsync()));

        Assert.All(results, r => Assert.Equal(results[0], r));
    }
}
