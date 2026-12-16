using Microsoft.Data.Sqlite;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Pasta temporária exclusiva do teste, apagada no Dispose.</summary>
public sealed class TempDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(), "noctua-tests", Guid.NewGuid().ToString("N"));

    public TempDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public string Combine(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Arquivo ainda preso por algum processo; o SO limpa a pasta temporária.
        }
    }
}
