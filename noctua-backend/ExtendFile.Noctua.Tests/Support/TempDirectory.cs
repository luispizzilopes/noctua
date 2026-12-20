using ExtendFile.Noctua.Infrastructure.Services.Execution;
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
        // Os objetos do .git são somente leitura no Windows; arquivo ainda preso por algum processo fica para o SO limpar.
        RobustDirectory.TryDelete(Path);
    }
}
