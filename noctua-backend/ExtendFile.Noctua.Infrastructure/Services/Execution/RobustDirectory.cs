namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>
/// Remove uma pasta inteira mesmo com arquivos somente leitura (os objetos do <c>.git</c> são assim no Windows) ou
/// momentaneamente em uso, tentando de novo por pouco tempo. Nunca lança por falha de E/S: devolve o que não deu para remover.
/// </summary>
public static class RobustDirectory
{
    public const int DefaultAttempts = 5;
    public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(100);

    /// <returns>Nulo se a pasta sumiu; senão, o último erro (a pasta, ou parte dela, ficou).</returns>
    public static Exception? TryDelete(string path, int attempts = DefaultAttempts, TimeSpan? delay = null)
    {
        Exception? last = null;
        var wait = delay ?? DefaultDelay;

        for (var attempt = 1; attempt <= Math.Max(1, attempts); attempt++)
        {
            try
            {
                if (!Directory.Exists(path))
                    return null;

                ClearReadOnly(path);
                Directory.Delete(path, recursive: true);
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                last = ex;
                if (attempt < attempts && wait > TimeSpan.Zero)
                    Thread.Sleep(wait * attempt);
            }
        }

        return Directory.Exists(path) ? last : null;
    }

    private static void ClearReadOnly(string path)
    {
        // Não segue links simbólicos: o que está do outro lado do link não é nosso para mexer.
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos("*", options))
        {
            if ((entry.Attributes & FileAttributes.ReadOnly) != 0)
                entry.Attributes &= ~FileAttributes.ReadOnly;
        }

        var root = new DirectoryInfo(path);
        if ((root.Attributes & FileAttributes.ReadOnly) != 0)
            root.Attributes &= ~FileAttributes.ReadOnly;
    }
}
