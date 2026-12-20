using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace ExtendFile.Noctua.Tests.FakeCli;

/// <summary>
/// CLI falso multiplataforma dos testes: imita o <c>claude</c> e o <c>gh</c> sem nunca falar com a Anthropic nem com o GitHub.
/// O comportamento vem de <c>fake.json</c>, ao lado do executável, e o que ele recebe (argumentos, stdin, pasta) fica em arquivos
/// nessa mesma pasta para os testes conferirem. Substitui os antigos scripts bash, que não rodavam no Windows.
/// </summary>
public static class Program
{
    private const string SleepFlag = "--noctua-fake-sleep";

    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 2 && args[0] == SleepFlag)
        {
            await Task.Delay(TimeSpan.FromSeconds(int.Parse(args[1])));
            return 0;
        }

        var directory = Path.GetDirectoryName(Environment.ProcessPath)!;
        var config = JsonSerializer.Deserialize<FakeConfig>(
            await File.ReadAllTextAsync(Path.Combine(directory, "fake.json")), JsonOptions)!;

        return config.Kind == "gh" ? await RunGhAsync(directory, config, args) : await RunClaudeAsync(directory, config, args);
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static async Task<int> RunGhAsync(string directory, FakeConfig config, string[] args)
    {
        NextCall(directory);
        await RecordArgumentsAsync(Path.Combine(directory, "args.bin"), args);
        await File.WriteAllTextAsync(Path.Combine(directory, "cwd.txt"), Directory.GetCurrentDirectory() + "\n");

        if (config.Fail)
        {
            await Console.Error.WriteLineAsync("gh: não autenticado");
            return 1;
        }

        await WriteStdoutAsync(Encoding.UTF8.GetBytes(config.Output + "\n"));
        return 0;
    }

    private static async Task<int> RunClaudeAsync(string directory, FakeConfig config, string[] args)
    {
        switch (args.FirstOrDefault())
        {
            case "--version":
                await WriteStdoutAsync(Encoding.UTF8.GetBytes(config.Version + "\n"));
                return 0;
            case "--help":
                if (!string.IsNullOrEmpty(config.HelpFixture))
                    await WriteStdoutAsync(await File.ReadAllBytesAsync(config.HelpFixture));
                return 0;
            case "auth":
                if (string.IsNullOrEmpty(config.AuthFixture))
                {
                    await Console.Error.WriteLineAsync("error: unknown command 'auth'");
                    return 1;
                }

                await WriteStdoutAsync(await File.ReadAllBytesAsync(config.AuthFixture));
                await WriteStdoutAsync("\n"u8.ToArray());
                return 0;
        }

        // Execução -p: registra o que recebeu.
        var n = NextCall(directory);
        await RecordArgumentsAsync(Path.Combine(directory, "args.bin"), args);
        await File.WriteAllTextAsync(Path.Combine(directory, "cwd.txt"), Directory.GetCurrentDirectory() + "\n");
        await File.WriteAllTextAsync(Path.Combine(directory, "run-id.txt"), Environment.GetEnvironmentVariable("NOCTUA_RUN_ID") ?? string.Empty);
        await File.WriteAllTextAsync(
            Path.Combine(directory, "api-key-seen.txt"),
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")) ? "no\n" : "yes\n");

        // Só termina quando o chamador fecha o stdin: se o runner esquecer de fechar, o teste trava aqui.
        await using (var stdin = Console.OpenStandardInput())
        await using (var file = File.Create(Path.Combine(directory, "stdin.txt")))
            await stdin.CopyToAsync(file);

        await RecordArgumentsAsync(Path.Combine(directory, $"args-{n}.bin"), args);
        File.Copy(Path.Combine(directory, "stdin.txt"), Path.Combine(directory, $"stdin-{n}.txt"), overwrite: true);

        var fixture = config.Fixture;
        if (config.Fixtures is { Length: > 0 })
            fixture = config.Fixtures[Math.Min(n - 1, config.Fixtures.Length - 1)];

        var hook = Path.Combine(directory, "hook.sh");
        if (File.Exists(hook) && !await RunHookAsync(hook, n))
            return 99;

        if (!string.IsNullOrEmpty(fixture))
            await WriteStdoutAsync(await File.ReadAllBytesAsync(fixture));
        if (!string.IsNullOrEmpty(config.StderrFixture))
        {
            await using var error = Console.OpenStandardError();
            await error.WriteAsync(await File.ReadAllBytesAsync(config.StderrFixture));
        }

        if (config.SpawnGrandchild)
        {
            var grandchild = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
            {
                ArgumentList = { SleepFlag, "300" },
                UseShellExecute = false
            })!;
            await File.WriteAllTextAsync(Path.Combine(directory, "grandchild.pid"), grandchild.Id + "\n");
        }

        if (config.Hang)
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "process.pid"), Environment.ProcessId + "\n");
            await Task.Delay(TimeSpan.FromSeconds(300));
        }

        return config.ExitCode;
    }

    /// <summary>Roda o hook (script bash que "trabalha" na pasta da invocação) com <c>n</c> no ambiente; a saída vai para o stderr.</summary>
    private static async Task<bool> RunHookAsync(string hook, int n)
    {
        var info = new ProcessStartInfo(FindBash())
        {
            ArgumentList = { hook },
            RedirectStandardOutput = true,
            UseShellExecute = false
        };
        info.Environment["n"] = n.ToString();

        using var process = Process.Start(info)!;
        await using var error = Console.OpenStandardError();
        await process.StandardOutput.BaseStream.CopyToAsync(error);
        await process.WaitForExitAsync();
        return process.ExitCode == 0;
    }

    /// <summary>No Windows o <c>bash</c> do PATH pode ser o do WSL; o que vale é o do Git for Windows, que o Noctua já exige.</summary>
    private static string FindBash()
    {
        if (!OperatingSystem.IsWindows())
            return "bash";

        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
        {
            if (!File.Exists(Path.Combine(folder, "git.exe")))
                continue;

            var root = Directory.GetParent(folder)?.FullName;
            var candidate = root is null ? null : Path.Combine(root, "bin", "bash.exe");
            if (candidate is not null && File.Exists(candidate))
                return candidate;
        }

        return "bash";
    }

    private static int NextCall(string directory)
    {
        var file = Path.Combine(directory, "calls.count");
        var current = File.Exists(file) && int.TryParse(File.ReadAllText(file).Trim(), out var value) ? value : 0;
        File.WriteAllText(file, (current + 1) + "\n");
        return current + 1;
    }

    /// <summary>Cada argumento seguido de NUL, como o <c>printf '%s\0'</c> dos scripts antigos.</summary>
    private static async Task RecordArgumentsAsync(string file, string[] args)
    {
        var bytes = new List<byte>();
        foreach (var arg in args)
        {
            bytes.AddRange(Encoding.UTF8.GetBytes(arg));
            bytes.Add(0);
        }

        await File.WriteAllBytesAsync(file, [.. bytes]);
    }

    private static async Task WriteStdoutAsync(byte[] bytes)
    {
        await using var output = Console.OpenStandardOutput();
        await output.WriteAsync(bytes);
        await output.FlushAsync();
    }

    private sealed record FakeConfig
    {
        public string Kind { get; init; } = "claude";
        public string? Fixture { get; init; }
        public string[]? Fixtures { get; init; }
        public string? StderrFixture { get; init; }
        public int ExitCode { get; init; }
        public bool Hang { get; init; }
        public bool SpawnGrandchild { get; init; }
        public string Version { get; init; } = "2.1.287 (Claude Code)";
        public string? AuthFixture { get; init; }
        public string? HelpFixture { get; init; }
        public bool Fail { get; init; }
        public string Output { get; init; } = string.Empty;
    }
}
