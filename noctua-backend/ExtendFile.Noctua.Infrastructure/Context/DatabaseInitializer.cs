using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Context;

public static class DatabaseInitializer
{
    /// <summary>
    /// Aplica as migrations pendentes e liga o modo WAL, permitindo leituras da API
    /// enquanto o worker de execução escreve.
    /// </summary>
    public static async Task InitializeAsync(AppDbContext context, CancellationToken cancellationToken = default)
    {
        await context.Database.MigrateAsync(cancellationToken);
        await TagNormalizationRepair.RunAsync(context, cancellationToken);
        await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
    }

    public static string BuildConnectionString(string databasePath)
        => $"Data Source={databasePath};Default Timeout=5;Foreign Keys=True";
}
