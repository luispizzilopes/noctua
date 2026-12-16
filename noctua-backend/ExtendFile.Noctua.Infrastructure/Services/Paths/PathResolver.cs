using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Paths;

public class PathResolver : IPathResolver
{
    /// <summary>Limite de links encadeados (o Linux usa 40) para não girar em ciclos.</summary>
    public const int MaxLinkHops = 40;

    public ResolvedPath Resolve(string path)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var canonical = Canonicalize(fullPath);

        // Ciclo de links: o caminho "não existe" de forma útil; o canônico fica igual ao digitado.
        if (canonical is null)
            return new ResolvedPath(fullPath, fullPath, Exists: false, IsDirectory: false);

        var isDirectory = Directory.Exists(canonical);
        return new ResolvedPath(fullPath, canonical, isDirectory || File.Exists(canonical), isDirectory);
    }

    public bool IsAccessible(string path)
    {
        try
        {
            if (!Directory.Exists(path))
                return false;

            using var entries = Directory.EnumerateFileSystemEntries(path).GetEnumerator();
            entries.MoveNext();
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Resolve os links simbólicos de <b>todos</b> os componentes do caminho, não só do último
    /// (por exemplo, no macOS <c>/var</c> é um link para <c>/private/var</c>).
    /// </summary>
    private static string? Canonicalize(string fullPath)
    {
        var pending = new Stack<string>();
        PushSegments(pending, fullPath);

        var current = Path.GetPathRoot(fullPath) ?? string.Empty;
        var hops = 0;

        while (pending.Count > 0)
        {
            var next = Path.Combine(current, pending.Pop());

            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            var target = info.LinkTarget;
            if (target is null)
            {
                current = next;
                continue;
            }

            if (++hops > MaxLinkHops)
                return null;

            // O alvo pode ser relativo ao diretório do link e pode conter outros links: recomeça dele,
            // antes do que ainda faltava percorrer.
            var resolved = Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(current, target));
            current = Path.GetPathRoot(resolved) ?? string.Empty;
            PushSegments(pending, resolved);
        }

        return Path.TrimEndingDirectorySeparator(current);
    }

    /// <summary>Empilha os segmentos (depois da raiz) de modo que o primeiro saia primeiro.</summary>
    private static void PushSegments(Stack<string> pending, string fullPath)
    {
        var root = Path.GetPathRoot(fullPath) ?? string.Empty;
        var segments = fullPath[root.Length..]
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        for (var i = segments.Length - 1; i >= 0; i--)
            pending.Push(segments[i]);
    }
}
