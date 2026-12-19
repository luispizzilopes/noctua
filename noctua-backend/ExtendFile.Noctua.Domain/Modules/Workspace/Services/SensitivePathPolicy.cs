using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Workspace.Services;

/// <summary>
/// Pastas que nunca podem ser espaço de trabalho (RN-P02). Serviço puro: trabalha só com
/// caminhos já absolutos (idealmente canônicos) e não toca no disco. Como cada etapa roda sem
/// ninguém olhando, o risco que isto evita é um espaço de trabalho dar acesso a chaves ou
/// credenciais. Comparação sem distinção de maiúsculas: no macOS e no Windows <c>.SSH</c> é a
/// mesma pasta que <c>.ssh</c>.
/// </summary>
public sealed class SensitivePathPolicy
{
    /// <summary>Pastas de chaves e credenciais, relativas à pasta pessoal. Bloqueadas com tudo que há dentro.</summary>
    public static readonly IReadOnlyList<string> HomeCredentialFolders =
    [
        ".ssh", ".gnupg", ".aws", ".azure", ".kube", ".docker", ".claude",
        ".password-store", ".config/gcloud", ".config/gh",
        "Library/Keychains", ".local/share/keyrings"
    ];

    /// <summary>Pastas de sistema (absolutas). Bloqueadas com tudo que há dentro.</summary>
    public static readonly IReadOnlyList<string> SystemFolders =
    [
        "/etc", "/bin", "/sbin", "/usr", "/lib", "/lib64", "/boot", "/dev", "/proc", "/sys",
        "/System", "/Library", "/private/etc"
    ];

    /// <summary>Pastas de credenciais do Windows, relativas a <c>%APPDATA%</c> e a <c>%LOCALAPPDATA%</c>.</summary>
    public static readonly IReadOnlyList<string> WindowsAppDataCredentialFolders =
    [
        "GitHub CLI", "gcloud", @"Microsoft\Credentials", @"Microsoft\Protect", @"Microsoft\Vault", @"Microsoft\SystemCertificates"
    ];

    public static readonly IReadOnlyList<string> WindowsLocalAppDataCredentialFolders =
    [
        @"Microsoft\Credentials", @"Microsoft\Vault"
    ];

    /// <summary>
    /// As pastas protegidas do Windows, montadas pelas variáveis de ambiente (nunca por letra de unidade fixa): as do sistema e as
    /// de credenciais. Variável ausente ou vazia é ignorada.
    /// </summary>
    public static (IReadOnlyList<string> System, IReadOnlyList<string> Credentials) WindowsProtectedFolders(Func<string, string?> environment)
    {
        static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        var system = new[] { "SystemRoot", "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432", "ProgramData" }
            .Select(name => Clean(environment(name))).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var credentials = new List<string>();
        if (Clean(environment("APPDATA")) is { } appData)
            credentials.AddRange(WindowsAppDataCredentialFolders.Select(relative => Path.Combine(appData, Native(relative))));
        if (Clean(environment("LOCALAPPDATA")) is { } localAppData)
            credentials.AddRange(WindowsLocalAppDataCredentialFolders.Select(relative => Path.Combine(localAppData, Native(relative))));

        return (system, credentials);
    }

    // As listas usam "\" (formato do Windows); no resto do mundo o separador é outro.
    private static string Native(string relative) => relative.Replace('\\', Path.DirectorySeparatorChar);

    private static readonly StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

    private readonly List<string> _homes;
    private readonly List<(string Path, string Description)> _protectedTrees = new();

    /// <param name="homeDirectories">Pasta pessoal (e a forma canônica dela, se diferente).</param>
    /// <param name="dataDirectories">Pasta de dados do Noctua (e a forma canônica dela, se diferente).</param>
    /// <param name="additionalSystemFolders">Pastas de sistema extras de quem chama (as do Windows).</param>
    /// <param name="additionalCredentialFolders">Pastas de credenciais extras de quem chama (as do Windows).</param>
    public SensitivePathPolicy(
        IEnumerable<string> homeDirectories, IEnumerable<string> dataDirectories,
        IEnumerable<string>? additionalSystemFolders = null, IEnumerable<string>? additionalCredentialFolders = null)
    {
        _homes = homeDirectories.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var home in _homes)
        {
            foreach (var relative in HomeCredentialFolders)
                _protectedTrees.Add((Combine(home, relative), "guarda chaves ou credenciais"));
        }

        foreach (var system in SystemFolders)
            _protectedTrees.Add((Normalize(system), "é uma pasta do sistema"));

        foreach (var system in (additionalSystemFolders ?? []).Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase))
            _protectedTrees.Add((system, "é uma pasta do sistema"));

        foreach (var credentials in (additionalCredentialFolders ?? []).Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase))
            _protectedTrees.Add((credentials, "guarda chaves ou credenciais"));

        foreach (var data in dataDirectories.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase))
            _protectedTrees.Add((data, "é a pasta de dados do próprio Noctua"));
    }

    public ErrorOr<Success> Check(string path)
    {
        var normalized = Normalize(path);

        if (IsFileSystemRoot(normalized))
            return WorkspaceErrors.PathSensitive(normalized, "é a raiz do sistema");

        foreach (var home in _homes)
        {
            if (Same(normalized, home))
                return WorkspaceErrors.PathSensitive(normalized, "é a pasta pessoal inteira");
            if (IsInside(home, normalized))
                return WorkspaceErrors.PathSensitive(normalized, "contém a pasta pessoal");
        }

        foreach (var (protectedPath, description) in _protectedTrees)
        {
            if (Same(normalized, protectedPath) || IsInside(normalized, protectedPath))
                return WorkspaceErrors.PathSensitive(normalized, $"{(Same(normalized, protectedPath) ? "é" : "está dentro de")} {protectedPath}, que {description}");
            if (IsInside(protectedPath, normalized))
                return WorkspaceErrors.PathSensitive(normalized, $"contém {protectedPath}, que {description}");
        }

        return Result.Success;
    }

    private static string Normalize(string path)
    {
        var full = Path.GetFullPath(path);
        return Path.TrimEndingDirectorySeparator(full);
    }

    private static string Combine(string home, string relative)
        => Normalize(Path.Combine(home, relative.Replace('/', Path.DirectorySeparatorChar)));

    private static bool IsFileSystemRoot(string normalized)
        => Path.GetPathRoot(normalized) is { } root && Same(root, normalized);

    private static bool Same(string a, string b) => string.Equals(a, b, Comparison);

    /// <summary><paramref name="child"/> está estritamente dentro de <paramref name="parent"/>.</summary>
    private static bool IsInside(string child, string parent)
        => child.Length > parent.Length
           && child.StartsWith(parent, Comparison)
           && child[parent.Length] == Path.DirectorySeparatorChar;
}
