using ErrorOr;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class ClaudeHelpParserTests
{
    [Fact]
    public void The_real_help_excerpt_yields_the_aliases_of_the_installed_cli()
    {
        var help = File.ReadAllText(FakeClaude.FixturePath("ajuda.txt"));

        Assert.Equal(["fable", "opus", "sonnet"], ClaudeHelpParser.ParseModelAliases(help));
    }

    [Fact]
    public void The_apostrophe_in_model_s_full_name_is_not_taken_as_an_alias()
    {
        var help = "  --model <model>   Model for the session. Use an alias (e.g. 'opus', or 'haiku') or a model's full name.\n  -n, --name <n>   x";

        Assert.Equal(["opus", "haiku"], ClaudeHelpParser.ParseModelAliases(help));
    }

    [Fact]
    public void Without_an_examples_clause_every_quoted_word_of_the_description_is_used()
    {
        var help = "  --model <model>   Pick 'alpha' or 'beta'.\n  --other  x";

        Assert.Equal(["alpha", "beta"], ClaudeHelpParser.ParseModelAliases(help));
    }

    [Fact]
    public void Repeated_aliases_appear_once_and_options_after_model_are_not_read()
    {
        var help = "  --model <model>   (e.g. 'opus', 'OPUS', 'sonnet')\n  --effort <l>   (e.g. 'high')";

        Assert.Equal(["opus", "sonnet"], ClaudeHelpParser.ParseModelAliases(help));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Usage: claude [options]\n  --other   sem a opção de modelo")]
    public void Help_without_a_model_option_gives_no_aliases(string? help)
    {
        Assert.Empty(ClaudeHelpParser.ParseModelAliases(help));
    }
}

public class ClaudeModelsTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private (ClaudeCodeCliRunner Runner, FakeClaude Fake) Setup(FakeClaudeOptions? options = null)
    {
        var fake = FakeClaude.Create(_temp, options);
        return (ClaudeTestKit.Runner(ClaudeTestKit.Settings(fake.ScriptPath)), fake);
    }

    [Fact]
    public async Task Listing_models_reads_the_aliases_from_the_installed_cli_help()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup();

        var models = await runner.ListModelsAsync();

        Assert.Equal(["fable", "opus", "sonnet"], models);
        Assert.Equal(0, fake.CallCount);   // `--help` não conta como execução
    }

    [Fact]
    public async Task Listing_models_without_the_cli_gives_an_empty_list_instead_of_a_stale_fixed_one()
    {
        var runner = ClaudeTestKit.Runner(ClaudeTestKit.Settings(_temp.Combine("claude-que-nao-existe")));

        Assert.Empty(await runner.ListModelsAsync());
    }

    [Fact]
    public async Task A_model_the_cli_accepts_is_reported_as_accepted_after_a_minimal_call()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });

        var result = await runner.TestModelAsync("claude-sonnet-5-5");

        Assert.False(result.IsError);
        Assert.True(result.Value.Accepted);
        Assert.Equal("claude-sonnet-5-5", result.Value.EffectiveModel);
        Assert.Contains("foi aceito", result.Value.Message);

        // Chamada mínima: um turno, sem ferramentas, numa pasta vazia que depois é apagada.
        var args = fake.Arguments;
        Assert.Equal("claude-sonnet-5-5", args[args.ToList().IndexOf("--model") + 1]);
        Assert.Equal("1", args[args.ToList().IndexOf("--max-turns") + 1]);
        Assert.DoesNotContain("--allowedTools", args);
        Assert.False(Directory.Exists(fake.WorkingDirectory));
    }

    [Fact]
    public async Task A_model_the_cli_refuses_is_a_result_not_an_error_and_carries_the_cli_message()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, _) = Setup(new FakeClaudeOptions
        {
            Fixture = "modelo-inexistente.jsonl", StandardErrorFixture = "modelo-inexistente.stderr.txt", ExitCode = 1
        });

        var result = await runner.TestModelAsync("modelo-que-nao-existe");

        Assert.False(result.IsError);
        Assert.False(result.Value.Accepted);
        Assert.StartsWith("There's an issue with the selected model (modelo-que-nao-existe)", result.Value.Message);
    }

    [Fact]
    public async Task A_usage_limit_during_the_test_is_inconclusive_so_it_is_an_error_not_a_refusal()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, _) = Setup(new FakeClaudeOptions { Fixture = "limite-de-uso.jsonl", ExitCode = 1 });

        var result = await runner.TestModelAsync("sonnet");

        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorType.Conflict, error.Type);
        Assert.Equal("Claude.TestModel.UsageLimit", error.Code);
        Assert.Contains("Não foi possível testar o modelo", error.Description);
    }

    [Fact]
    public async Task A_missing_login_during_the_test_is_a_configuration_error()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, _) = Setup(new FakeClaudeOptions { Fixture = "nao-autenticado.jsonl", ExitCode = 1 });

        var result = await runner.TestModelAsync("sonnet");

        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorType.Validation, error.Type);
        Assert.Equal("Claude.TestModel.NotAuthenticated", error.Code);
    }

    [Fact]
    public async Task A_missing_cli_during_the_test_is_a_configuration_error()
    {
        var runner = ClaudeTestKit.Runner(ClaudeTestKit.Settings(_temp.Combine("claude-que-nao-existe")));

        var result = await runner.TestModelAsync("sonnet");

        Assert.Equal("Claude.TestModel.CliNotFound", Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData("--dangerously-skip-permissions")]
    [InlineData("opus sonnet")]
    [InlineData("")]
    public async Task A_model_name_that_could_become_an_option_is_refused_without_calling_the_cli(string model)
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });

        var result = await runner.TestModelAsync(model);

        Assert.Equal(ErrorType.Validation, Assert.Single(result.Errors).Type);
        Assert.Equal(0, fake.CallCount);
    }

    [Fact]
    public async Task The_temporary_test_folder_is_removed_even_when_the_test_fails()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "rede.jsonl", ExitCode = 1 });

        var result = await runner.TestModelAsync("sonnet");

        Assert.True(result.IsError);
        Assert.False(Directory.Exists(fake.WorkingDirectory));
    }
}
