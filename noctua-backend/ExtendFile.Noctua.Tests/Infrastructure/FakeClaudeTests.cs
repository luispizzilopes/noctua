using System.Diagnostics;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>O CLI falso e as fixtures são a base de todos os testes do adaptador: antes de confiar neles, confere-se que reproduzem o que dizem.</summary>
public class FakeClaudeTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(
        string script, string stdin = "", params string[] args)
    {
        var info = new ProcessStartInfo(script)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            // O CLI falso escreve UTF-8; sem isso o Windows decodifica com a página de código do console e corrompe os acentos.
            StandardInputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteAsync(stdin);
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        return (process.ExitCode, await output, await error);
    }

    public static IEnumerable<object[]> StreamFixtures() =>
        new[]
        {
            "sucesso", "leitura-de-arquivos", "ferramenta-negada", "limite-de-uso", "limite-de-uso-texto",
            "nao-autenticado", "modelo-inexistente", "linha-desconhecida", "rede", "sobrecarregado",
            "credito-insuficiente", "max-turns", "desconhecido", "sem-resultado"
        }.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(StreamFixtures))]
    public async Task Every_stream_fixture_is_reproduced_byte_for_byte(string name)
    {
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = name + ".jsonl" });

        var (exit, output, _) = await RunAsync(fake.ScriptPath, "instrução", "-p", "--output-format", "stream-json");

        Assert.Equal(0, exit);
        Assert.Equal(await File.ReadAllTextAsync(FakeClaude.FixturePath(name + ".jsonl")), output);
        Assert.NotEmpty(output);
    }

    [Fact]
    public async Task Stderr_fixture_and_exit_code_are_reproduced()
    {
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions
        {
            Fixture = "modelo-inexistente.jsonl",
            StandardErrorFixture = "modelo-inexistente.stderr.txt",
            ExitCode = 1
        });

        var (exit, _, error) = await RunAsync(fake.ScriptPath, "x", "-p");

        Assert.Equal(1, exit);
        Assert.Contains("[claude-code:unrecognized_model]", error);
    }

    [Fact]
    public async Task The_fake_records_arguments_exactly_stdin_directory_and_environment()
    {
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "sucesso.jsonl" });

        await RunAsync(fake.ScriptPath, "linha 1\nlinha 2 com 'aspas' e $variavel", "-p", "--append-system-prompt=duas\nlinhas", "com espaço");

        Assert.Equal(1, fake.CallCount);
        Assert.Equal(["-p", "--append-system-prompt=duas\nlinhas", "com espaço"], fake.Arguments);
        Assert.Equal("linha 1\nlinha 2 com 'aspas' e $variavel", fake.StandardInput);
        Assert.False(string.IsNullOrWhiteSpace(fake.WorkingDirectory));
        Assert.Equal(string.Empty, fake.RunId);
    }

    [Fact]
    public async Task Version_help_and_auth_status_subcommands_answer_without_recording_a_run()
    {
        var fake = FakeClaude.Create(_temp);

        Assert.Contains("2.1.287", (await RunAsync(fake.ScriptPath, "", "--version")).Output);
        Assert.Contains("--model <model>", (await RunAsync(fake.ScriptPath, "", "--help")).Output);
        var auth = await RunAsync(fake.ScriptPath, "", "auth", "status", "--json");
        using (var json = System.Text.Json.JsonDocument.Parse(auth.Output))
            Assert.True(json.RootElement.GetProperty("loggedIn").GetBoolean());
        Assert.Equal(0, fake.CallCount);
    }

    [Fact]
    public async Task An_old_cli_without_the_auth_subcommand_fails_like_the_real_one()
    {
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { AuthStatusFixture = null });

        var (exit, _, error) = await RunAsync(fake.ScriptPath, "", "auth", "status", "--json");

        Assert.Equal(1, exit);
        Assert.Contains("unknown command", error);
    }

    [Fact]
    public async Task A_hanging_cli_prints_its_lines_then_keeps_running_with_a_grandchild()
    {
        var fake = FakeClaude.Create(_temp, new FakeClaudeOptions { Fixture = "sem-resultado.jsonl", Hang = true, SpawnGrandchild = true });
        var info = new ProcessStartInfo(fake.ScriptPath)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false
        };
        info.ArgumentList.Add("-p");
        using var process = Process.Start(info)!;
        process.StandardInput.Close();

        try
        {
            var first = await process.StandardOutput.ReadLineAsync();
            using (var json = System.Text.Json.JsonDocument.Parse(first!))
                Assert.Equal("system", json.RootElement.GetProperty("type").GetString());

            // Espera o script registrar os pids.
            for (var i = 0; i < 50 && fake.GrandchildPid is null; i++)
                await Task.Delay(100);

            Assert.NotNull(fake.GrandchildPid);
            Assert.True(FakeClaude.IsAlive(fake.GrandchildPid!.Value));
            Assert.False(process.HasExited);
        }
        finally
        {
            // Mesmo que uma asserção falhe, nada fica rodando.
            process.Kill(entireProcessTree: true);
            if (fake.GrandchildPid is { } pid && FakeClaude.IsAlive(pid))
                Process.GetProcessById(pid).Kill();
        }
    }
}
