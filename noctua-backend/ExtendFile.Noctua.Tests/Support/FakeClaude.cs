using System.Text;

namespace ExtendFile.Noctua.Tests.Support;

public sealed record FakeClaudeOptions
{
    /// <summary>Fixture (de <c>Fixtures/ClaudeCode</c>) reproduzida no stdout nas execuções <c>-p</c>.</summary>
    public string? Fixture { get; init; }

    /// <summary>Fixture escrita no stderr.</summary>
    public string? StandardErrorFixture { get; init; }

    /// <summary>Uma fixture por chamada <c>-p</c>, na ordem; a última se repete. Tem prioridade sobre <see cref="Fixture"/>.</summary>
    public IReadOnlyList<string>? Fixtures { get; init; }

    /// <summary>
    /// Script bash que roda na pasta da invocação antes de a fixture ser impressa, com <c>$n</c> = número da chamada. É como
    /// o CLI falso "trabalha": cria arquivos, faz commits.
    /// </summary>
    public string? Hook { get; init; }

    public int ExitCode { get; init; }

    /// <summary>Depois de imprimir a fixture, dorme 5 minutos (etapa travada).</summary>
    public bool Hang { get; init; }

    /// <summary>Antes de travar, lança um processo neto que também dorme (para provar que a árvore inteira morre).</summary>
    public bool SpawnGrandchild { get; init; }

    public string Version { get; init; } = "2.1.287 (Claude Code)";

    /// <summary>Resposta de <c>auth status --json</c> (nome de fixture). Nulo: o subcomando não existe (CLI antigo).</summary>
    public string? AuthStatusFixture { get; init; } = "auth-status.json";

    /// <summary>Resposta de <c>--help</c> (nome de fixture).</summary>
    public string? HelpFixture { get; init; } = "ajuda.txt";
}

/// <summary>
/// CLI falso: um executável que imita o <c>claude</c> reproduzindo fixtures, sem nunca falar com a Anthropic.
/// Cada instância é uma pasta própria, com os parâmetros em <c>fake.json</c>, para testes paralelos não se atrapalharem.
/// Registra o que recebeu (argumentos, stdin, pasta, variáveis) para os testes conferirem. Roda igual no Windows, macOS e Linux.
/// </summary>
public sealed class FakeClaude
{
    public static string FixturePath(string name)
        => Path.Combine(AppContext.BaseDirectory, "Fixtures", "ClaudeCode", name);

    private readonly string _directory;

    /// <summary>Caminho do executável falso (<c>claude</c>, ou <c>claude.exe</c> no Windows).</summary>
    public string ScriptPath { get; }

    private FakeClaude(string directory, string scriptPath)
    {
        _directory = directory;
        ScriptPath = scriptPath;
    }

    public static FakeClaude Create(TempDirectory temp, FakeClaudeOptions? options = null)
    {
        options ??= new FakeClaudeOptions();
        var directory = temp.Combine("fake-claude-" + Guid.NewGuid().ToString("N")[..8]);

        static string? Fixture(string? name) => name is null ? null : FixturePath(name);

        var executable = FakeCliInstaller.Install(directory, "claude", new
        {
            kind = "claude",
            fixture = Fixture(options.Fixture),
            fixtures = options.Fixtures?.Select(f => FixturePath(f)).ToArray(),
            stderrFixture = Fixture(options.StandardErrorFixture),
            exitCode = options.ExitCode,
            hang = options.Hang,
            spawnGrandchild = options.SpawnGrandchild,
            version = options.Version,
            authFixture = Fixture(options.AuthStatusFixture),
            helpFixture = Fixture(options.HelpFixture)
        });

        if (options.Hook is not null)
            File.WriteAllText(Path.Combine(directory, "hook.sh"), options.Hook.Replace("\r\n", "\n"), new UTF8Encoding(false));

        return new FakeClaude(directory, executable);
    }

    public int CallCount => File.Exists(Path.Combine(_directory, "calls.count"))
        ? int.Parse(File.ReadAllText(Path.Combine(_directory, "calls.count")).Trim())
        : 0;

    /// <summary>Argumentos da última execução <c>-p</c>, exatamente como chegaram (separados por NUL no registro).</summary>
    public IReadOnlyList<string> Arguments
        => File.ReadAllText(Path.Combine(_directory, "args.bin"), Encoding.UTF8)
            .Split('\0', StringSplitOptions.None)[..^1];

    /// <summary>Argumentos da chamada <paramref name="call"/> (a primeira é 1).</summary>
    public IReadOnlyList<string> ArgumentsOf(int call)
        => File.ReadAllText(Path.Combine(_directory, $"args-{call}.bin"), Encoding.UTF8).Split('\0', StringSplitOptions.None)[..^1];

    public string StandardInputOf(int call) => File.ReadAllText(Path.Combine(_directory, $"stdin-{call}.txt"), Encoding.UTF8);

    public string StandardInput => File.ReadAllText(Path.Combine(_directory, "stdin.txt"), Encoding.UTF8);
    public string WorkingDirectory => File.ReadAllText(Path.Combine(_directory, "cwd.txt")).Trim();
    public string RunId => File.ReadAllText(Path.Combine(_directory, "run-id.txt"));
    public bool SawApiKey => File.ReadAllText(Path.Combine(_directory, "api-key-seen.txt")).Trim() == "yes";

    public int? GrandchildPid => ReadPid("grandchild.pid");
    public int? ProcessPid => ReadPid("process.pid");

    private int? ReadPid(string file)
    {
        var path = Path.Combine(_directory, file);
        return File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out var pid) ? pid : null;
    }

    /// <summary>O processo ainda existe? (<c>kill -0</c>, sem enviar sinal nenhum.)</summary>
    public static bool IsAlive(int pid)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
