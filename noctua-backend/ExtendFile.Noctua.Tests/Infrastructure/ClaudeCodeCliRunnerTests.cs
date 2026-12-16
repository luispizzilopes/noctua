using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Infrastructure.Services.Paths;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>O runner de verdade (processo real) contra o CLI falso; nada fala com a Anthropic.</summary>
public class ClaudeCodeCliRunnerTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly string _work;

    public ClaudeCodeCliRunnerTests()
    {
        _work = _temp.Combine("trabalho");
        Directory.CreateDirectory(_work);
    }

    public void Dispose() => _temp.Dispose();

    private (ClaudeCodeCliRunner Runner, FakeClaude Fake) Setup(FakeClaudeOptions? options = null)
    {
        var fake = FakeClaude.Create(_temp, options);
        return (ClaudeTestKit.Runner(ClaudeTestKit.Settings(fake.ScriptPath)), fake);
    }

    private ClaudeInvocation Invocation() => ClaudeTestKit.Invocation(_work);

    private static ClaudeFailure FailureOf(IEnumerable<ClaudeEvent> events) => events.OfType<ClaudeError>().Single().Failure;

    private static async Task AssertDeadAsync(int? pid)
    {
        if (pid is null)
            return;   // o script nem chegou a criar o processo: nada a matar
        Assert.True(await ClaudeTestKit.WaitUntilAsync(() => !FakeClaude.IsAlive(pid.Value)), $"o processo {pid} continua vivo");
    }

    // ---------- invocação

    [Fact]
    public async Task The_spec_scenario_runs_in_the_step_folder_with_those_parameters_and_no_credentials()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });
        var runId = Guid.NewGuid();

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation() with
        {
            Model = "sonnet", MaxTurns = 20, AllowedTools = ["Read", "WebSearch"], RunId = runId
        }));

        Assert.Equal(1, fake.CallCount);
        var args = fake.Arguments;
        Assert.Equal("sonnet", args[args.ToList().IndexOf("--model") + 1]);
        Assert.Equal("20", args[args.ToList().IndexOf("--max-turns") + 1]);
        Assert.Equal(["Read", "WebSearch"], args.Skip(args.ToList().IndexOf("--allowedTools") + 1).Take(2));
        Assert.DoesNotContain("--dangerously-skip-permissions", args);

        var resolver = new PathResolver();
        Assert.Equal(resolver.Resolve(_work).CanonicalPath, resolver.Resolve(fake.WorkingDirectory).CanonicalPath);
        Assert.Equal(runId.ToString(), fake.RunId);
        Assert.Equal("Pesquise as novidades e resuma.", fake.StandardInput);

        // O Noctua não passa credencial nenhuma: o ambiente chega ao CLI exatamente como estava.
        Assert.Equal(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") is not null, fake.SawApiKey);
        Assert.DoesNotContain(args, a => a.Contains("ANTHROPIC", StringComparison.OrdinalIgnoreCase));

        Assert.IsType<ClaudeStarted>(events[0]);
        Assert.False(((ClaudeStarted)events[0]).Unrestricted);
        Assert.Contains(events, e => e is ClaudeText);
        Assert.IsType<ClaudeResult>(events[^1]);
        Assert.DoesNotContain(events, e => e is ClaudeError);
    }

    [Fact]
    public async Task A_successful_run_ignores_noise_on_stderr()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, _) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl", StandardErrorFixture = "argumento-invalido.stderr.txt" });

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation()));

        Assert.DoesNotContain(events, e => e is ClaudeError);
    }

    [Fact]
    public async Task The_instruction_travels_through_stdin_even_when_it_is_huge_and_never_through_arguments()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });
        var instruction = "Segredo resolvido: SEGREDO-123\n" + new string('x', 3 * 1024 * 1024);

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation() with { Instruction = instruction }));

        Assert.DoesNotContain(events, e => e is ClaudeError);
        Assert.Equal(instruction.Length, fake.StandardInput.Length);
        Assert.Equal(instruction, fake.StandardInput);
        Assert.DoesNotContain(fake.Arguments, a => a.Contains("SEGREDO-123"));
    }

    [Fact]
    public async Task Unrestricted_mode_uses_the_flag_and_marks_the_started_event_with_the_alert()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation() with { Unrestricted = true }));

        Assert.Contains("--dangerously-skip-permissions", fake.Arguments);
        Assert.True(Assert.IsType<ClaudeStarted>(events[0]).Unrestricted);
    }

    [Fact]
    public async Task Events_come_in_the_order_the_stream_wrote_them()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, _) = Setup(new FakeClaudeOptions { Fixture = "ferramenta-negada.jsonl" });

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation()));

        var kinds = events.Select(e => e.GetType().Name).ToList();
        Assert.Equal("ClaudeStarted", kinds[0]);
        Assert.True(kinds.IndexOf(nameof(ClaudeToolUse)) < kinds.IndexOf(nameof(ClaudeToolDenied)));
        Assert.True(kinds.LastIndexOf(nameof(ClaudeToolDenied)) < kinds.IndexOf(nameof(ClaudeUsage)));
        Assert.Equal(nameof(ClaudeResult), kinds[^1]);
    }

    [Fact]
    public async Task Two_runs_at_the_same_time_do_not_interfere()
    {
        if (!FakeClaude.IsSupported) return;
        var (runnerA, fakeA) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });
        var (runnerB, fakeB) = Setup(new FakeClaudeOptions { Fixture = "leitura-de-arquivos.jsonl" });

        var results = await Task.WhenAll(
            ClaudeTestKit.CollectAsync(runnerA.RunAsync(Invocation() with { Instruction = "A" })),
            ClaudeTestKit.CollectAsync(runnerB.RunAsync(Invocation() with { Instruction = "B" })));

        Assert.Equal("A", fakeA.StandardInput);
        Assert.Equal("B", fakeB.StandardInput);
        Assert.Empty(results[0].OfType<ClaudeToolUse>());
        Assert.Equal(2, results[1].OfType<ClaudeToolUse>().Count());
    }

    // ---------- falhas antes de rodar

    [Fact]
    public async Task A_missing_cli_ends_the_stream_with_a_cli_not_found_failure()
    {
        var runner = ClaudeTestKit.Runner(ClaudeTestKit.Settings(_temp.Combine("claude-que-nao-existe")));

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation()));

        var failure = FailureOf(events);
        Assert.Equal(ClaudeFailureKind.CliNotFound, failure.Kind);
        Assert.True(failure.IsConfiguration);
        Assert.False(failure.IsTemporary);
        Assert.Contains("PATH", failure.Message);
        Assert.Single(events);
    }

    [Fact]
    public async Task A_missing_working_folder_is_refused_without_starting_the_process()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation() with { WorkingDirectory = _temp.Combine("nao-existe") }));

        Assert.Equal(ClaudeFailureKind.InvalidArguments, FailureOf(events).Kind);
        Assert.Equal(0, fake.CallCount);
    }

    [Theory]
    [InlineData("--dangerously-skip-permissions")]
    [InlineData("opus;reboot")]
    public async Task An_invocation_that_could_inject_options_never_reaches_the_cli(string model)
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation() with { Model = model }));

        Assert.Equal(ClaudeFailureKind.InvalidArguments, FailureOf(events).Kind);
        Assert.Equal(0, fake.CallCount);
    }

    // ---------- tempo máximo, cancelamento e árvore de processos

    [Fact]
    public async Task When_the_time_limit_passes_the_process_and_its_children_are_killed_and_the_failure_is_a_timeout()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sem-resultado.jsonl", Hang = true, SpawnGrandchild = true });
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation() with { Timeout = TimeSpan.FromSeconds(2) }));

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(20), "esperou o sleep de 5 minutos do CLI travado");
        var failure = FailureOf(events);
        Assert.Equal(ClaudeFailureKind.Timeout, failure.Kind);
        Assert.False(failure.IsTemporary);
        Assert.False(failure.IsConfiguration);
        Assert.Contains("tempo máximo", failure.Message);
        // Tudo o que veio antes do travamento foi entregue.
        Assert.IsType<ClaudeStarted>(events[0]);
        Assert.Contains(events, e => e is ClaudeText);

        // O script registrou os pids antes do limite estourar; sem isso, "morreu" não provaria nada.
        Assert.NotNull(fake.ProcessPid);
        Assert.NotNull(fake.GrandchildPid);
        await AssertDeadAsync(fake.ProcessPid);
        await AssertDeadAsync(fake.GrandchildPid);
    }

    [Fact]
    public async Task Cancelling_ends_the_stream_with_a_cancelled_failure_and_kills_the_whole_tree()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sem-resultado.jsonl", Hang = true, SpawnGrandchild = true });
        using var cancellation = new CancellationTokenSource();
        var events = new List<ClaudeEvent>();

        var run = Task.Run(async () =>
        {
            await foreach (var claudeEvent in runner.RunAsync(Invocation() with { Timeout = TimeSpan.FromMinutes(5) }, cancellation.Token))
                events.Add(claudeEvent);
        });

        // Só cancela depois que o script já criou o neto: assim a verificação da árvore é de verdade.
        Assert.True(await ClaudeTestKit.WaitUntilAsync(() => fake.GrandchildPid is not null && fake.ProcessPid is not null));
        await cancellation.CancelAsync();
        await run.WaitAsync(TimeSpan.FromSeconds(30));   // não lança: cancelamento é uma falha, não uma exceção

        var failure = FailureOf(events);
        Assert.Equal(ClaudeFailureKind.Cancelled, failure.Kind);
        Assert.Equal("A etapa foi cancelada.", failure.Message);
        Assert.IsType<ClaudeError>(events[^1]);

        await AssertDeadAsync(fake.ProcessPid);
        await AssertDeadAsync(fake.GrandchildPid);
    }

    [Fact]
    public async Task A_consumer_that_stops_reading_kills_the_process_instead_of_leaving_it_running()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, fake) = Setup(new FakeClaudeOptions { Fixture = "sem-resultado.jsonl", Hang = true, SpawnGrandchild = true });

        await using (var enumerator = runner.RunAsync(Invocation() with { Timeout = TimeSpan.FromMinutes(5) }).GetAsyncEnumerator())
        {
            Assert.True(await enumerator.MoveNextAsync());
            Assert.IsType<ClaudeStarted>(enumerator.Current);
            Assert.True(await ClaudeTestKit.WaitUntilAsync(() => fake.GrandchildPid is not null && fake.ProcessPid is not null));
        }   // sai sem ler o resto

        await AssertDeadAsync(fake.ProcessPid);
        await AssertDeadAsync(fake.GrandchildPid);
    }

    [Fact]
    public async Task A_cancelled_token_before_starting_still_ends_cleanly()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, _) = Setup(new FakeClaudeOptions { Fixture = "sucesso.jsonl" });
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation(), cancellation.Token));

        Assert.Equal(ClaudeFailureKind.Cancelled, FailureOf(events).Kind);
    }

    [Fact]
    public async Task A_process_that_dies_without_a_result_ends_with_one_error_after_everything_it_said()
    {
        if (!FakeClaude.IsSupported) return;
        var (runner, _) = Setup(new FakeClaudeOptions { Fixture = "sem-resultado.jsonl", ExitCode = 1 });

        var events = await ClaudeTestKit.CollectAsync(runner.RunAsync(Invocation()));

        Assert.Contains(events, e => e is ClaudeText);
        var failure = FailureOf(events);
        Assert.Equal(ClaudeFailureKind.Unknown, failure.Kind);
        Assert.Equal(1, failure.MaxRetries);
        Assert.IsType<ClaudeError>(events[^1]);
        Assert.Single(events.OfType<ClaudeError>());
    }
}
