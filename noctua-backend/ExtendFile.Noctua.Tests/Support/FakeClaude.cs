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
/// CLI falso: um script que imita o <c>claude</c> reproduzindo fixtures, sem nunca falar com a Anthropic.
/// Cada instância é um script próprio, com os parâmetros embutidos, para testes paralelos não se atrapalharem.
/// Registra o que recebeu (argumentos, stdin, pasta, variáveis) para os testes conferirem.
/// </summary>
public sealed class FakeClaude
{
    public static bool IsSupported => !OperatingSystem.IsWindows();

    public static string FixturePath(string name)
        => Path.Combine(AppContext.BaseDirectory, "Fixtures", "ClaudeCode", name);

    private readonly string _directory;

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
        Directory.CreateDirectory(directory);
        var scriptPath = Path.Combine(directory, "claude");

        string Fixture(string? name) => name is null ? string.Empty : FixturePath(name);

        var script = new StringBuilder();
        script.AppendLine("#!/usr/bin/env bash");
        script.AppendLine("# Gerado por FakeClaude (testes). Imita o `claude` CLI; nunca fala com a Anthropic.");
        script.AppendLine($"DIR={Quote(directory)}");
        script.AppendLine($"FIXTURE={Quote(Fixture(options.Fixture))}");
        script.AppendLine($"FIXTURES=({string.Join(' ', (options.Fixtures ?? []).Select(f => Quote(Fixture(f))))})");
        script.AppendLine($"STDERR_FIXTURE={Quote(Fixture(options.StandardErrorFixture))}");
        script.AppendLine($"EXIT_CODE={options.ExitCode}");
        script.AppendLine($"HANG={(options.Hang ? 1 : 0)}");
        script.AppendLine($"SPAWN_GRANDCHILD={(options.SpawnGrandchild ? 1 : 0)}");
        script.AppendLine($"VERSION_TEXT={Quote(options.Version)}");
        script.AppendLine($"AUTH_FIXTURE={Quote(Fixture(options.AuthStatusFixture))}");
        script.AppendLine($"HELP_FIXTURE={Quote(Fixture(options.HelpFixture))}");
        script.Append("""
case "${1:-}" in
  --version)
    printf '%s\n' "$VERSION_TEXT"
    exit 0 ;;
  --help)
    [ -n "$HELP_FIXTURE" ] && cat "$HELP_FIXTURE"
    exit 0 ;;
  auth)
    if [ -z "$AUTH_FIXTURE" ]; then
      echo "error: unknown command 'auth'" >&2
      exit 1
    fi
    cat "$AUTH_FIXTURE"
    echo
    exit 0 ;;
esac

# ---- execução -p: registra o que recebeu
n=$(( $(cat "$DIR/calls.count" 2>/dev/null || echo 0) + 1 ))
echo "$n" > "$DIR/calls.count"
printf '%s\0' "$@" > "$DIR/args.bin"
pwd > "$DIR/cwd.txt"
printf '%s' "${NOCTUA_RUN_ID:-}" > "$DIR/run-id.txt"
if [ -n "${ANTHROPIC_API_KEY:-}" ]; then echo yes > "$DIR/api-key-seen.txt"; else echo no > "$DIR/api-key-seen.txt"; fi
# Só termina quando o chamador fecha o stdin: se o runner esquecer de fechar, o teste trava aqui.
cat > "$DIR/stdin.txt"
printf '%s\0' "$@" > "$DIR/args-$n.bin"
cp "$DIR/stdin.txt" "$DIR/stdin-$n.txt"

if [ "${#FIXTURES[@]}" -gt 0 ]; then
  idx=$(( n - 1 ))
  if [ "$idx" -ge "${#FIXTURES[@]}" ]; then idx=$(( ${#FIXTURES[@]} - 1 )); fi
  FIXTURE="${FIXTURES[$idx]}"
fi
if [ -f "$DIR/hook.sh" ]; then export n; bash "$DIR/hook.sh" >&2 || exit 99; fi

if [ -n "$FIXTURE" ]; then cat "$FIXTURE"; fi
if [ -n "$STDERR_FIXTURE" ]; then cat "$STDERR_FIXTURE" >&2; fi

if [ "$SPAWN_GRANDCHILD" = "1" ]; then
  sleep 300 &
  echo $! > "$DIR/grandchild.pid"
fi
if [ "$HANG" = "1" ]; then
  echo $$ > "$DIR/process.pid"
  sleep 300
fi
exit "$EXIT_CODE"
""");

        if (options.Hook is not null)
            File.WriteAllText(Path.Combine(directory, "hook.sh"), options.Hook.Replace("\r\n", "\n"), new UTF8Encoding(false));

        File.WriteAllText(scriptPath, script.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(scriptPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        return new FakeClaude(directory, scriptPath);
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

    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";
}
