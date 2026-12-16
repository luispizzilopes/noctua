using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Classificação das falhas (RN-E06): primeiro pura, depois de ponta a ponta pelas fixtures.</summary>
public class ClaudeErrorClassifierTests : IDisposable
{
    private static readonly DateTime Now = FakeClock.DefaultNow;   // 2026-12-16 01:00 UTC
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private static ClaudeFailure Classify(StreamEvidence? stream = null, string stderr = "", int? exitCode = 1, TimeZoneInfo? zone = null)
        => ClaudeErrorClassifier.Classify(new FailureEvidence(exitCode, stderr, stream ?? new StreamEvidence()), Now, zone ?? TimeZoneInfo.Utc);

    private static StreamEvidence Result(string? text = null, string? assistantError = null, int? status = null, string? apiText = null,
        string? subtype = "success", string? terminal = null) => new()
    {
        SawResult = true,
        ResultIsError = true,
        ResultText = text,
        AssistantError = assistantError,
        ApiErrorStatus = status,
        ApiErrorText = apiText,
        ResultSubtype = subtype,
        TerminalReason = terminal
    };

    // ---------- configuração: tentar de novo não adianta

    [Fact]
    public void An_unknown_model_is_a_configuration_failure_by_the_assistant_error_field()
    {
        var failure = Classify(Result("There's an issue with the selected model (x).", assistantError: "model_not_found", status: 404));

        Assert.Equal(ClaudeFailureKind.ModelNotFound, failure.Kind);
        Assert.True(failure.IsConfiguration);
        Assert.False(failure.IsTemporary);
        Assert.Contains("perfil de modelo", failure.Message);
    }

    [Fact]
    public void An_unknown_model_is_recognised_from_the_stderr_tag_alone()
    {
        var failure = Classify(stderr: "[claude-code:unrecognized_model] {\"model\":\"x\"}");

        Assert.Equal(ClaudeFailureKind.ModelNotFound, failure.Kind);
    }

    [Fact]
    public void A_404_with_the_selected_model_text_is_an_unknown_model_but_a_bare_404_is_not()
    {
        Assert.Equal(ClaudeFailureKind.ModelNotFound,
            Classify(Result("There's an issue with the selected model (x). It may not exist or you may not have access to it.", status: 404)).Kind);
        Assert.Equal(ClaudeFailureKind.Unknown, Classify(Result("Not Found", status: 404)).Kind);
    }

    [Theory]
    [InlineData("authentication_failed", null, "qualquer")]
    [InlineData(null, 401, "qualquer")]
    [InlineData(null, null, "Not logged in · Please run /login")]
    [InlineData(null, null, "Invalid API key · Please run /login")]
    [InlineData(null, null, "OAuth token has expired")]
    public void Missing_or_invalid_login_is_a_configuration_failure_that_points_to_the_claude_cli(string? assistantError, int? status, string text)
    {
        var failure = Classify(Result(text, assistantError, status));

        Assert.Equal(ClaudeFailureKind.NotAuthenticated, failure.Kind);
        Assert.True(failure.IsConfiguration);
        Assert.Contains("rode `claude`", failure.Message);
        Assert.Contains("nunca pede nem guarda", failure.Message);
    }

    [Theory]
    [InlineData("billing_error", "qualquer")]
    [InlineData(null, "Credit balance is too low")]
    public void No_credit_is_a_configuration_failure(string? assistantError, string text)
    {
        Assert.Equal(ClaudeFailureKind.InsufficientCredit, Classify(Result(text, assistantError)).Kind);
    }

    [Theory]
    [InlineData("error_max_turns", null)]
    [InlineData("success", "max_turns")]
    public void Running_out_of_turns_is_a_configuration_failure(string subtype, string? terminal)
    {
        var failure = Classify(Result("", subtype: subtype, terminal: terminal));

        Assert.Equal(ClaudeFailureKind.MaxTurnsReached, failure.Kind);
        Assert.True(failure.IsConfiguration);
        Assert.Contains("limite de turnos", failure.Message);
    }

    [Fact]
    public void A_command_line_complaint_without_any_result_means_invalid_arguments()
    {
        var failure = Classify(stderr: "error: unknown option '--opcao'\n", exitCode: 1);

        Assert.Equal(ClaudeFailureKind.InvalidArguments, failure.Kind);
        Assert.True(failure.IsConfiguration);
        Assert.Equal("error: unknown option '--opcao'", failure.Detail);
    }

    [Fact]
    public void The_same_words_after_a_result_do_not_mean_invalid_arguments()
    {
        var failure = Classify(Result("Something odd"), stderr: "error: unknown option in the user's script");

        Assert.NotEqual(ClaudeFailureKind.InvalidArguments, failure.Kind);
    }

    // ---------- temporárias: vale esperar

    [Fact]
    public void A_usage_limit_with_an_epoch_gives_the_exact_release_time()
    {
        var epoch = new DateTimeOffset(2026, 12, 16, 15, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

        var failure = Classify(Result($"Claude AI usage limit reached|{epoch}", assistantError: "rate_limit", status: 429));

        Assert.Equal(ClaudeFailureKind.UsageLimit, failure.Kind);
        Assert.True(failure.IsTemporary);
        Assert.Equal(new DateTime(2026, 12, 16, 15, 0, 0, DateTimeKind.Utc), failure.ReleaseAtUtc);
        Assert.Contains("16/12 às 15:00 (UTC)", failure.Message);
    }

    [Fact]
    public void A_usage_limit_with_a_local_time_uses_the_instance_zone()
    {
        var failure = Classify(Result("5-hour limit reached ∙ resets 3pm", assistantError: "rate_limit", status: 429),
            zone: TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"));

        Assert.Equal(new DateTime(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc), failure.ReleaseAtUtc);
    }

    [Fact]
    public void A_usage_limit_whose_time_cannot_be_read_is_still_a_usage_limit_with_no_release_time()
    {
        var failure = Classify(Result("You've hit your limit", assistantError: "rate_limit", status: 429));

        Assert.Equal(ClaudeFailureKind.UsageLimit, failure.Kind);
        Assert.Null(failure.ReleaseAtUtc);
        Assert.True(failure.IsTemporary);
    }

    [Theory]
    [InlineData("rate_limit", null)]
    [InlineData(null, 429)]
    public void A_plain_rate_limit_without_limit_text_is_temporary_without_a_release_time(string? assistantError, int? status)
    {
        var failure = Classify(Result("Too many requests", assistantError, status));

        Assert.Equal(ClaudeFailureKind.RateLimited, failure.Kind);
        Assert.True(failure.IsTemporary);
        Assert.Null(failure.ReleaseAtUtc);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(503)]
    [InlineData(504)]
    [InlineData(529)]
    public void Server_side_http_errors_mean_the_model_is_unavailable(int status)
    {
        var failure = Classify(Result("API Error", status: status));

        Assert.Equal(ClaudeFailureKind.ModelUnavailable, failure.Kind);
        Assert.True(failure.IsTemporary);
    }

    [Theory]
    [InlineData("Overloaded")]
    [InlineData("overloaded_error")]
    [InlineData("Service Unavailable")]
    public void Overload_texts_mean_the_model_is_unavailable(string text)
    {
        Assert.Equal(ClaudeFailureKind.ModelUnavailable, Classify(Result(text)).Kind);
    }

    [Theory]
    [InlineData("API Error: Unable to connect to API (ENOTFOUND)")]
    [InlineData("connect ECONNREFUSED 127.0.0.1:443")]
    [InlineData("read ETIMEDOUT")]
    [InlineData("ECONNRESET")]
    [InlineData("fetch failed")]
    [InlineData("Request timed out")]
    [InlineData("getaddrinfo EAI_AGAIN api.anthropic.com")]
    public void Network_problems_are_temporary(string text)
    {
        var failure = Classify(Result(text));

        Assert.Equal(ClaudeFailureKind.Network, failure.Kind);
        Assert.True(failure.IsTemporary);
    }

    [Fact]
    public void A_network_error_only_on_stderr_is_still_found()
    {
        Assert.Equal(ClaudeFailureKind.Network, Classify(stderr: "Error: connect ECONNREFUSED 10.0.0.1:443", exitCode: 1).Kind);
    }

    [Fact]
    public void Something_unrecognised_is_temporary_but_with_a_single_retry()
    {
        var failure = Classify(Result("Something unexpected happened"));

        Assert.Equal(ClaudeFailureKind.Unknown, failure.Kind);
        Assert.True(failure.IsTemporary);
        Assert.False(failure.IsConfiguration);
        Assert.Equal(1, failure.MaxRetries);
        Assert.Equal("Something unexpected happened", failure.Detail);
    }

    [Fact]
    public void Dying_without_any_result_is_unknown_with_its_own_message()
    {
        var failure = Classify(exitCode: 137);

        Assert.Equal(ClaudeFailureKind.Unknown, failure.Kind);
        Assert.Contains("sem devolver resultado", failure.Message);
    }

    // ---------- precedência e detalhe

    [Fact]
    public void An_unknown_model_wins_over_words_that_look_like_other_problems()
    {
        var failure = Classify(Result("There's an issue with the selected model. Network ECONNRESET overloaded", assistantError: "model_not_found", status: 404));

        Assert.Equal(ClaudeFailureKind.ModelNotFound, failure.Kind);
    }

    [Fact]
    public void The_detail_prefers_the_result_text_then_the_api_error_text_then_the_first_real_stderr_line()
    {
        Assert.Equal("do resultado", Classify(Result("do resultado", apiText: "da api"), "linha stderr").Detail);
        Assert.Equal("da api", Classify(Result(null, apiText: "da api"), "linha stderr").Detail);
        Assert.Equal("linha real", Classify(stderr: "Warning: no stdin data received in 3s\nlinha real\noutra").Detail);
    }

    [Fact]
    public void A_long_detail_is_cut()
    {
        var failure = Classify(Result(new string('x', 5000)));

        Assert.Equal(1001, failure.Detail!.Length);
        Assert.EndsWith("…", failure.Detail);
    }

    // ---------- fábricas e categorias

    [Fact]
    public void Timeout_cancelled_and_missing_cli_have_their_own_kinds_and_messages()
    {
        var timeout = ClaudeErrorClassifier.Timeout(TimeSpan.FromMinutes(30));
        var shortTimeout = ClaudeErrorClassifier.Timeout(TimeSpan.FromSeconds(45));
        var cancelled = ClaudeErrorClassifier.Cancelled();
        var missing = ClaudeErrorClassifier.CliNotFound("claude");

        Assert.Equal(ClaudeFailureKind.Timeout, timeout.Kind);
        Assert.Contains("30 min", timeout.Message);
        Assert.Contains("45 s", shortTimeout.Message);
        Assert.Equal(ClaudeFailureKind.Cancelled, cancelled.Kind);
        Assert.Equal(ClaudeFailureKind.CliNotFound, missing.Kind);
        Assert.Contains("\"claude\"", missing.Message);
    }

    [Fact]
    public void Every_failure_kind_is_exactly_one_of_temporary_configuration_or_neither()
    {
        var temporary = new[] { ClaudeFailureKind.UsageLimit, ClaudeFailureKind.RateLimited, ClaudeFailureKind.Network, ClaudeFailureKind.ModelUnavailable, ClaudeFailureKind.Unknown };
        var configuration = new[]
        {
            ClaudeFailureKind.CliNotFound, ClaudeFailureKind.NotAuthenticated, ClaudeFailureKind.ModelNotFound,
            ClaudeFailureKind.InvalidArguments, ClaudeFailureKind.InsufficientCredit, ClaudeFailureKind.MaxTurnsReached
        };

        foreach (var kind in Enum.GetValues<ClaudeFailureKind>())
        {
            var failure = new ClaudeFailure(kind, "m");
            Assert.Equal(temporary.Contains(kind), failure.IsTemporary);
            Assert.Equal(configuration.Contains(kind), failure.IsConfiguration);
            Assert.False(failure.IsTemporary && failure.IsConfiguration);
        }
    }

    // ---------- de ponta a ponta: fixtures → processo real → classificação

    public static IEnumerable<object?[]> FailureFixtures() =>
    [
        ["limite-de-uso", null, 1, ClaudeFailureKind.UsageLimit],
        ["limite-de-uso-texto", null, 1, ClaudeFailureKind.UsageLimit],
        ["rede", null, 1, ClaudeFailureKind.Network],
        ["sobrecarregado", null, 1, ClaudeFailureKind.ModelUnavailable],
        ["nao-autenticado", null, 1, ClaudeFailureKind.NotAuthenticated],
        ["modelo-inexistente", "modelo-inexistente.stderr.txt", 1, ClaudeFailureKind.ModelNotFound],
        ["credito-insuficiente", null, 1, ClaudeFailureKind.InsufficientCredit],
        ["max-turns", null, 1, ClaudeFailureKind.MaxTurnsReached],
        ["desconhecido", null, 1, ClaudeFailureKind.Unknown],
        ["sem-resultado", null, 1, ClaudeFailureKind.Unknown]
    ];

    [Theory]
    [MemberData(nameof(FailureFixtures))]
    public async Task Each_failure_fixture_ends_the_real_stream_with_the_expected_classification(
        string fixture, string? stderrFixture, int exitCode, ClaudeFailureKind expected)
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = fixture + ".jsonl", StandardErrorFixture = stderrFixture, ExitCode = exitCode });
        var runner = ClaudeTestKit.Runner(ClaudeTestKit.Settings(fake.ScriptPath));
        var work = _temp.Combine("trabalho");
        Directory.CreateDirectory(work);

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(ClaudeTestKit.Invocation(work)));

        var error = Assert.IsType<ClaudeError>(events[^1]);
        Assert.Equal(expected, error.Failure.Kind);
        Assert.Single(events.OfType<ClaudeError>());
        if (fixture != "sem-resultado")
            Assert.True(events.OfType<ClaudeResult>().Single().IsError);   // o resultado de erro também é entregue
    }

    [Fact]
    public async Task The_usage_limit_fixture_reports_the_release_time_in_utc()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "limite-de-uso.jsonl", ExitCode = 1 });
        var work = _temp.Combine("trabalho");
        Directory.CreateDirectory(work);

        var events = await ClaudeTestKit.CollectAsync(ClaudeTestKit.Runner(ClaudeTestKit.Settings(fake.ScriptPath)).RunAsync(ClaudeTestKit.Invocation(work)));

        var failure = events.OfType<ClaudeError>().Single().Failure;
        Assert.Equal(new DateTime(2026, 12, 16, 15, 0, 0, DateTimeKind.Utc), failure.ReleaseAtUtc);
        Assert.True(failure.IsTemporary);
    }

    [Fact]
    public async Task The_local_time_limit_fixture_uses_the_instance_time_zone()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "limite-de-uso-texto.jsonl", ExitCode = 1 });
        var work = _temp.Combine("trabalho");
        Directory.CreateDirectory(work);
        var runner = ClaudeTestKit.Runner(ClaudeTestKit.Settings(fake.ScriptPath), zone: TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo"));

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(ClaudeTestKit.Invocation(work)));

        Assert.Equal(new DateTime(2026, 12, 16, 18, 0, 0, DateTimeKind.Utc), events.OfType<ClaudeError>().Single().Failure.ReleaseAtUtc);
    }

    [Fact]
    public async Task The_unknown_model_fixture_keeps_the_original_claude_code_message_as_detail()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions
        {
            Fixture = "modelo-inexistente.jsonl", StandardErrorFixture = "modelo-inexistente.stderr.txt", ExitCode = 1
        });
        var work = _temp.Combine("trabalho");
        Directory.CreateDirectory(work);

        var events = await ClaudeTestKit.CollectAsync(ClaudeTestKit.Runner(ClaudeTestKit.Settings(fake.ScriptPath)).RunAsync(ClaudeTestKit.Invocation(work)));

        var failure = events.OfType<ClaudeError>().Single().Failure;
        Assert.StartsWith("There's an issue with the selected model (modelo-que-nao-existe)", failure.Detail);
        Assert.Contains("perfil de modelo", failure.Message);   // a orientação ao usuário está em português
    }

    [Fact]
    public async Task A_cli_that_rejects_its_arguments_is_classified_from_stderr_alone()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { StandardErrorFixture = "argumento-invalido.stderr.txt", ExitCode = 1 });
        var work = _temp.Combine("trabalho");
        Directory.CreateDirectory(work);

        var events = await ClaudeTestKit.CollectAsync(ClaudeTestKit.Runner(ClaudeTestKit.Settings(fake.ScriptPath)).RunAsync(ClaudeTestKit.Invocation(work)));

        Assert.Equal(ClaudeFailureKind.InvalidArguments, events.OfType<ClaudeError>().Single().Failure.Kind);
    }
}
