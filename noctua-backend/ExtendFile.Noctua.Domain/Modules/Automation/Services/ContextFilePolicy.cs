namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Arquivos de contexto de uma etapa ficam dentro do espaço de trabalho dela (RN-S03, RN-P01). Conferência léxica.</summary>
public static class ContextFilePolicy
{
    private static StringComparison Comparison
        => OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <summary>Caminho relativo que sobe com ".." para além da raiz.</summary>
    public static bool EscapesRelative(string file)
        => !Path.IsPathRooted(file) && !IsInside("/workspace", file);

    public static bool IsInside(string workspacePath, string file)
    {
        var root = Path.GetFullPath(workspacePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var full = Path.GetFullPath(Path.IsPathRooted(file) ? file : Path.Combine(root, file));
        return full.StartsWith(root + Path.DirectorySeparatorChar, Comparison);
    }
}
