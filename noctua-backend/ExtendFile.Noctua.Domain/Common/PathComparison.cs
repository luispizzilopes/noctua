namespace ExtendFile.Noctua.Domain.Common;

/// <summary>
/// Comparação de caminhos coerente com o sistema de arquivos: não diferencia maiúsculas no Windows e no macOS (onde o disco
/// costuma ser assim) e diferencia no Linux. Conferência léxica; links simbólicos são resolvidos por quem chama.
/// </summary>
public static class PathComparison
{
    public static StringComparison ForCurrentSystem
        => OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    public static bool Same(string a, string b, StringComparison? comparison = null)
        => string.Equals(Trim(a), Trim(b), comparison ?? ForCurrentSystem);

    /// <summary><paramref name="path"/> está estritamente dentro de <paramref name="root"/> (ambos já absolutos).</summary>
    public static bool IsInside(string root, string path, StringComparison? comparison = null)
    {
        var folder = Trim(root);
        return path.StartsWith(folder + Path.DirectorySeparatorChar, comparison ?? ForCurrentSystem);
    }

    private static string Trim(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
