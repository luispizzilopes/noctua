using System.Runtime.Versioning;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>
/// Sistema operacional e requisitos dele. No Windows: o Git for Windows (o Claude Code executa os comandos dos passos pelo Git
/// Bash) e os caminhos longos habilitados no sistema (worktrees com <c>node_modules</c>). Nos outros sistemas, nada a avisar.
/// </summary>
public sealed class PlatformInfo : IPlatformInfo
{
    public const string GitMissing =
        "O Git for Windows não foi encontrado. O Claude Code precisa dele para executar comandos nos passos: instale-o em git-scm.com e reinicie o Noctua.";

    public const string LongPathsDisabled =
        "Os caminhos longos estão desativados no Windows. Repositórios com pastas muito profundas (como node_modules) podem falhar: ative \"LongPathsEnabled\" (registro do Windows ou política de grupo).";

    private readonly string _gitBinary;
    private readonly bool _isWindows;
    private readonly ExecutableEnvironment _environment;
    private readonly Func<int?> _longPathsEnabled;

    public PlatformInfo(string gitBinary = "git", bool? isWindows = null, ExecutableEnvironment? environment = null, Func<int?>? longPathsEnabled = null)
    {
        _gitBinary = gitBinary;
        _isWindows = isWindows ?? OperatingSystem.IsWindows();
        _environment = environment ?? ExecutableEnvironment.Current;
        _longPathsEnabled = longPathsEnabled ?? ReadLongPathsEnabled;
    }

    string IPlatformInfo.OperatingSystem => Name;

    public string Name => _isWindows ? "windows" : System.OperatingSystem.IsMacOS() ? "macos" : "linux";

    public Task<PlatformCheck> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!_isWindows)
            return Task.FromResult(new PlatformCheck([], true, null));

        var warnings = new List<string>();
        var hasGit = ExecutableLocator.Resolve(_gitBinary, _environment with { IsWindows = true }) is not null;
        if (!hasGit)
            warnings.Add(GitMissing);
        if (_longPathsEnabled() != 1)
            warnings.Add(LongPathsDisabled);

        return Task.FromResult(new PlatformCheck(warnings, hasGit, hasGit ? null : GitMissing));
    }

    private static int? ReadLongPathsEnabled()
        => OperatingSystem.IsWindows() ? ReadRegistry() : null;

    [SupportedOSPlatform("windows")]
    private static int? ReadRegistry()
    {
        try
        {
            return Microsoft.Win32.Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", null) as int?;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
