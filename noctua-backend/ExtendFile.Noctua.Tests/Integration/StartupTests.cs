using System.Net;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Presentation.Hubs;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class StartupTests
{
    [Fact]
    public async Task First_start_creates_data_folder_and_database()
    {
        using var factory = new NoctuaWebApplicationFactory();
        var response = await factory.CreateClient().GetAsync("/api/v1/instance/status/public");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paths = factory.Services.GetRequiredService<NoctuaPaths>();
        Assert.Equal(Path.GetFullPath(factory.Home.Path), paths.Root);
        Assert.True(File.Exists(paths.Database));
        Assert.True(Directory.Exists(paths.Logs));
        Assert.True(Directory.Exists(paths.Tmp));
        Assert.True(Directory.Exists(paths.Worktrees));
        Assert.True(Directory.Exists(paths.Keys));

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.Contains((await context.Database.GetAppliedMigrationsAsync()), m => m.EndsWith("_Initial"));
    }

    [Fact]
    public async Task Cascade_tables_come_from_the_migrations()
    {
        using var factory = new NoctuaWebApplicationFactory();
        _ = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var objects = await context.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table'")
            .ToListAsync();

        foreach (var table in new[] { "Approvals", "ItemRuns", "StepOutputVersions", "ConditionEvaluations" })
            Assert.Contains(table, objects);

        var columns = await context.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM pragma_table_info('Runs')")
            .ToListAsync();
        Assert.Contains("ActiveRepeatStepKey", columns);
        Assert.Contains("NextItemIndex", columns);
    }

    [Fact]
    public async Task Workspace_and_secret_tables_come_from_the_migrations_with_unique_case_insensitive_names()
    {
        using var factory = new NoctuaWebApplicationFactory();
        _ = factory.CreateClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var objects = await context.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type IN ('table','index')")
            .ToListAsync();
        Assert.Contains("Workspaces", objects);
        Assert.Contains("Secrets", objects);
        Assert.Contains("IX_Workspaces_Name", objects);
        Assert.Contains("IX_Workspaces_Path", objects);
        Assert.Contains("IX_Secrets_Name", objects);

        var workspaceSql = await context.Database
            .SqlQueryRaw<string>("SELECT sql AS Value FROM sqlite_master WHERE name = 'Workspaces'")
            .SingleAsync();
        Assert.Contains("COLLATE NOCASE", workspaceSql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Version", workspaceSql);

        var secretSql = await context.Database
            .SqlQueryRaw<string>("SELECT sql AS Value FROM sqlite_master WHERE name = 'Secrets'")
            .SingleAsync();
        Assert.Contains("EncryptedValue", secretSql);
        Assert.DoesNotContain("PlainValue", secretSql);
    }

    [Fact]
    public async Task Existing_database_is_migrated_and_keeps_its_data()
    {
        var home = new TempDirectory();
        var databasePath = home.Combine("noctua.db");
        await using (var connection = new SqliteConnection($"Data Source={databasePath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE Legado (Nome TEXT); INSERT INTO Legado VALUES ('dado do usuário');";
            await command.ExecuteNonQueryAsync();
        }

        using var factory = new NoctuaWebApplicationFactory(home);
        _ = factory.CreateClient();

        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        var legacy = await context.Database.SqlQueryRaw<string>("SELECT Nome AS Value FROM Legado").ToListAsync();
        Assert.Equal(["dado do usuário"], legacy);
        var journal = await context.Database.SqlQueryRaw<string>("SELECT journal_mode AS Value FROM pragma_journal_mode").ToListAsync();
        Assert.Equal(["wal"], journal);
    }

    [Fact]
    public async Task Hub_accepts_connections_and_receives_realtime_events()
    {
        using var factory = new NoctuaWebApplicationFactory();
        await using var connection = HubClient.Build(factory, await factory.GetTokenAsync());

        var received = new TaskCompletionSource<string>();
        connection.On<string>("Ping", message => received.TrySetResult(message));
        await connection.StartAsync();
        Assert.Equal(HubConnectionState.Connected, connection.State);

        await factory.Services.GetRequiredService<IRealtimeNotifier>().PublishAsync("Ping", "olá");

        Assert.Equal("olá", await received.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
