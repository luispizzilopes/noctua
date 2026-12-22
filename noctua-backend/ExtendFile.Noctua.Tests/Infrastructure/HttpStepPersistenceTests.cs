using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>A requisição da etapa HTTP e a allowlist da instância no SQLite real, com as migrations aplicadas de verdade (RN-H02, RN-H11).</summary>
public class HttpStepPersistenceTests : IDisposable
{
    private const string PreviousMigration = "20261222121506_AddFoldersAndTags";

    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private AppDbContext Migrations()
        => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(DatabaseInitializer.BuildConnectionString(DatabasePath)).Options);

    private static readonly StepHttp Request = new(
        HttpVerb.Post, "https://api.exemplo.com/jobs/{id}",
        [new HttpPair("Authorization", "Bearer {segredos.API_TOKEN}")], [new HttpPair("q", "1")],
        new HttpBody(HttpBodyKind.Json, """{"a":1}"""), [200, 201], 45, VerifyTls: false, StoreBody: true, RetryNonIdempotent: true);

    private async Task<(Guid Free, Guid Http)> SaveBothAsync()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var free = Create(Doc("Antiga", steps: [Step("pesquisa")]));
            var http = Create(Doc("Nova", steps: [Step("chamar", instruction: "", type: ActionType.Http) with { Http = Request }], variables: [new VariableDocument("id", "1")]));
            await unitOfWork.AutomationRepository.AddAsync(free);
            await unitOfWork.AutomationRepository.AddAsync(http);
            await unitOfWork.CommitAsync();
            return (free.Id, http.Id);
        }
    }

    private async Task<(StepHttp? Free, StepHttp? Http)> LoadAsync(Guid free, Guid http)
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var old = await unitOfWork.AutomationRepository.GetByIdAsync(free);
            var modern = await unitOfWork.AutomationRepository.GetByIdAsync(http);
            return (old!.Steps.Single().Http, modern!.Steps.Single().Http);
        }
    }

    [Fact]
    public async Task The_request_round_trips_and_old_and_new_automations_live_in_the_same_database()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (free, http) = await SaveBothAsync();

        var loaded = await LoadAsync(free, http);

        Assert.Null(loaded.Free);
        Assert.Equal(Request.Url, loaded.Http!.Url);
        Assert.Equal(Request.Headers, loaded.Http.Headers);
        Assert.Equal(Request.Query, loaded.Http.Query);
        Assert.Equal(HttpBodyKind.Json, loaded.Http.Body!.Kind);
        Assert.Equal(Request.Body!.Text, loaded.Http.Body.Text);
        Assert.Equal([200, 201], loaded.Http.AcceptedStatuses);
        Assert.Equal(45, loaded.Http.TimeoutSeconds);
        Assert.False(loaded.Http.VerifyTls);
        Assert.True(loaded.Http.StoreBody);
        Assert.True(loaded.Http.RetryNonIdempotent);
    }

    [Fact]
    public async Task Automations_saved_before_the_migration_survive_it_and_the_allowlist_starts_empty()
    {
        await using (var context = Migrations())
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration);
        }

        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (free, http) = await SaveBothAsync();

        // Volta e avança: as linhas existentes continuam e as colunas novas recebem os padrões.
        await using (var context = Migrations())
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration);
            await migrator.MigrateAsync();
        }

        var loaded = await LoadAsync(free, http);
        Assert.Null(loaded.Free);
        Assert.Null(loaded.Http);

        var (context2, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var settings = await unitOfWork.InstanceSettingsRepository.GetSnapshotAsync();
            Assert.Empty(settings.HttpHosts);
        }
    }

    [Fact]
    public async Task The_allowlist_round_trips_through_the_settings_row()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();

        var (context1, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context1)
        {
            var settings = await unitOfWork.InstanceSettingsRepository.GetAsync();
            Assert.False(settings.SetHttpHostAllowlist(["Localhost:3000", "interno.local"]).IsError);
            await unitOfWork.CommitAsync();
        }

        var (context2, reader, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            Assert.Equal(["localhost:3000", "interno.local"], (await reader.InstanceSettingsRepository.GetAsync()).HttpHostAllowlist);
        }
    }
}
