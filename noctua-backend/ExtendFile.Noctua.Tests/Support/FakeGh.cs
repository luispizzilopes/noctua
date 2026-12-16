using System.Text;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>O <c>gh</c> falso: registra os argumentos e devolve o link de um PR; nunca fala com o GitHub.</summary>
public sealed class FakeGh
{
    public const string PullRequestUrl = "https://github.com/acme/kerdos/pull/7";

    private readonly string _directory;

    public string ScriptPath { get; }

    private FakeGh(string directory, string scriptPath)
    {
        _directory = directory;
        ScriptPath = scriptPath;
    }

    public static FakeGh Create(TempDirectory temp, bool fail = false)
    {
        var directory = temp.Combine("fake-gh-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(directory);
        var scriptPath = Path.Combine(directory, "gh");

        var script = $$"""
            #!/usr/bin/env bash
            DIR='{{directory.Replace("'", "'\\''")}}'
            n=$(( $(cat "$DIR/calls.count" 2>/dev/null || echo 0) + 1 ))
            echo "$n" > "$DIR/calls.count"
            printf '%s\0' "$@" > "$DIR/args.bin"
            pwd > "$DIR/cwd.txt"
            if [ "{{(fail ? 1 : 0)}}" = "1" ]; then echo "gh: não autenticado" >&2; exit 1; fi
            echo "{{PullRequestUrl}}"
            """;
        File.WriteAllText(scriptPath, script.Replace("\r\n", "\n"), new UTF8Encoding(false));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(scriptPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        return new FakeGh(directory, scriptPath);
    }

    public int CallCount => File.Exists(Path.Combine(_directory, "calls.count"))
        ? int.Parse(File.ReadAllText(Path.Combine(_directory, "calls.count")).Trim())
        : 0;

    public IReadOnlyList<string> Arguments
        => File.ReadAllText(Path.Combine(_directory, "args.bin"), Encoding.UTF8).Split('\0')[..^1];

    public string Argument(string option)
    {
        var args = Arguments;
        return args[args.ToList().IndexOf(option) + 1];
    }
}
