using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>O que o localizador consulta do sistema; separado para os testes simularem outro sistema.</summary>
public sealed record ExecutableEnvironment(
    bool IsWindows,
    string? PathVariable,
    string? PathExtVariable,
    string HomeDirectory,
    string? AppData,
    char PathSeparator,
    Func<string, bool> FileExists,
    Func<string, string?> ReadText)
{
    public static ExecutableEnvironment Current { get; } = new(
        OperatingSystem.IsWindows(),
        Environment.GetEnvironmentVariable("PATH"),
        Environment.GetEnvironmentVariable("PATHEXT"),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetEnvironmentVariable("APPDATA"),
        Path.PathSeparator,
        File.Exists,
        path =>
        {
            try { return File.ReadAllText(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        });
}

/// <summary>Como iniciar um executável: o arquivo e os argumentos (já na forma final, um por item).</summary>
public sealed record ExecutableCommand(string FileName, IReadOnlyList<string> Arguments);

/// <summary>
/// Acha <c>claude</c>, <c>git</c> e <c>gh</c> (RN: suporte ao Windows). No macOS e no Linux nada muda: o nome vai como veio e o
/// sistema o procura no PATH. No Windows, procura no PATH com as extensões de <c>PATHEXT</c> e em locais conhecidos; um atalho
/// <c>.cmd</c> do npm é desembrulhado (roda o <c>.exe</c> ou o <c>node</c> que ele chama), porque passar os argumentos por
/// <c>cmd.exe</c> deixaria <c>%</c>, <c>&amp;</c> e quebras de linha do prompt serem interpretados.
/// </summary>
public static partial class ExecutableLocator
{
    private static readonly string[] DefaultExtensions = [".COM", ".EXE", ".BAT", ".CMD"];

    // O que um atalho do npm chama: node "%dp0%\...\cli.js" %* ou "%dp0%\...\claude.exe" %*
    [GeneratedRegex(@"""%(?:~dp0|dp0)%?\\?(?<target>[^""]+?\.(?:js|exe))""", RegexOptions.IgnoreCase)]
    private static partial Regex ShimTarget();

    public static ExecutableCommand Prepare(string binary, IEnumerable<string> arguments, ExecutableEnvironment? environment = null)
    {
        var env = environment ?? ExecutableEnvironment.Current;
        var args = arguments.ToList();
        if (!env.IsWindows)
            return new ExecutableCommand(binary, args);

        var resolved = Resolve(binary, env);
        if (resolved is null)
            return new ExecutableCommand(binary, args);

        var extension = Path.GetExtension(resolved);
        if (!extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".bat", StringComparison.OrdinalIgnoreCase))
            return new ExecutableCommand(resolved, args);

        return Unwrap(resolved, args, env) ?? new ExecutableCommand(resolved, args);
    }

    /// <summary>O caminho completo do executável no Windows, ou nulo se não achar (ou fora do Windows).</summary>
    public static string? Resolve(string binary, ExecutableEnvironment? environment = null)
    {
        var env = environment ?? ExecutableEnvironment.Current;
        if (!env.IsWindows || string.IsNullOrWhiteSpace(binary))
            return null;

        var extensions = (env.PathExtVariable ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.StartsWith('.') ? e : "." + e).ToList();
        if (extensions.Count == 0)
            extensions.AddRange(DefaultExtensions);

        IEnumerable<string> directories;
        if (Path.IsPathRooted(binary) || binary.Contains('\\') || binary.Contains('/'))
        {
            directories = [string.Empty];
        }
        else
        {
            directories = (env.PathVariable ?? string.Empty)
                .Split(env.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Concat(KnownDirectories(env));
        }

        foreach (var directory in directories)
        {
            var baseName = directory.Length == 0 ? binary : Path.Combine(directory.Trim('"'), binary);
            if (Path.HasExtension(baseName) && env.FileExists(baseName))
                return baseName;

            foreach (var extension in extensions)
            {
                var candidate = baseName + extension.ToLowerInvariant();
                if (env.FileExists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    private static IEnumerable<string> KnownDirectories(ExecutableEnvironment env)
    {
        if (env.HomeDirectory.Length > 0)
            yield return Path.Combine(env.HomeDirectory, ".local", "bin");
        if (!string.IsNullOrWhiteSpace(env.AppData))
            yield return Path.Combine(env.AppData, "npm");
    }

    private static ExecutableCommand? Unwrap(string shim, List<string> args, ExecutableEnvironment env)
    {
        var text = env.ReadText(shim);
        if (text is null)
            return null;

        // O atalho cita o node.exe e o programa; vale o script .js ou, na falta dele, um .exe que não seja o node.
        var targets = ShimTarget().Matches(text).Select(m => m.Groups["target"].Value).ToList();
        var chosen = targets.FirstOrDefault(t => t.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
                     ?? targets.FirstOrDefault(t => !Path.GetFileName(t.Replace('\\', '/')).Equals("node.exe", StringComparison.OrdinalIgnoreCase));
        if (chosen is null)
            return null;

        var directory = Path.GetDirectoryName(shim) ?? string.Empty;
        var target = Path.Combine(directory, chosen.Replace('\\', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar));
        if (!env.FileExists(target))
            return null;

        if (Path.GetExtension(target).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            return new ExecutableCommand(target, args);

        // Script do Node: o node ao lado do atalho (instalação global do npm) ou o do PATH.
        var node = Path.Combine(directory, "node.exe");
        var nodePath = env.FileExists(node) ? node : Resolve("node", env);
        return nodePath is null ? null : new ExecutableCommand(nodePath, [target, .. args]);
    }
}
