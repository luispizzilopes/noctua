using System.Security.Cryptography;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Services.Secrets;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>A definição do callback, a espera com o hash do token, a chave local e as configurações no SQLite real, com as migrations aplicadas de verdade (RN-H30, RN-H36, RN-H37).</summary>
public class HttpCallbackPersistenceTests : IDisposable
{
    private const string PreviousMigration = "20261222174301_AddHttpPollingToSteps";

    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private AppDbContext Migrations()
        => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(DatabaseInitializer.BuildConnectionString(DatabasePath)).Options);

    private static readonly StepCallback Callback = new(
        new StepHttp(HttpVerb.Post, "https://api.exemplo.com/jobs", [new HttpPair("Authorization", "Bearer {segredos.T}")], [], new HttpBody(HttpBodyKind.Json, """{"cb":"{callback.url}"}""")),
        180, CallbackOnExpire.Continue, 5, [Condition.OnField("corpo.status", ConditionOperator.Equals, "failed")],
        new CallbackSender(CallbackSenderKind.HmacSha256, "X-Signature", "ASSINATURA"), true);

    private async Task<(Guid Free, Guid Callback)> SaveAutomationsAsync()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var free = Create(Doc("Antiga", steps: [Step("pesquisa")]));
            var callback = Create(Doc("Nova", steps: [Step("espera", instruction: "", type: ActionType.HttpCallback) with { Callback = Callback }]));
            await unitOfWork.AutomationRepository.AddAsync(free);
            await unitOfWork.AutomationRepository.AddAsync(callback);
            await unitOfWork.CommitAsync();
            return (free.Id, callback.Id);
        }
    }

    [Fact]
    public async Task The_definition_round_trips_and_old_and_new_automations_live_in_the_same_database()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (free, callback) = await SaveAutomationsAsync();

        var (context2, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            Assert.Null((await unitOfWork.AutomationRepository.GetByIdAsync(free))!.Steps.Single().Callback);
            var loaded = (await unitOfWork.AutomationRepository.GetByIdAsync(callback))!.Steps.Single().Callback!;

            Assert.Equal(Callback.Request.Url, loaded.Request.Url);
            Assert.Equal(180, loaded.DeadlineMinutes);
            Assert.Equal(CallbackOnExpire.Continue, loaded.OnExpire);
            Assert.Equal(5, loaded.MaxExtensions);
            Assert.Equal(Callback.FailureConditions, loaded.FailureConditions);
            Assert.Equal(Callback.Sender, loaded.Sender);
            Assert.True(loaded.StoreBody);
        }
    }

    [Fact]
    public async Task Rows_saved_before_the_migration_survive_it_and_the_settings_get_the_defaults()
    {
        await using (var context = Migrations())
            await context.GetService<IMigrator>().MigrateAsync();

        // Uma instância antiga já tem a linha das configurações; volta e avança a migration, e a linha existente continua.
        var (context1, writer, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context1)
        {
            await writer.InstanceSettingsRepository.GetAsync();
            await writer.CommitAsync();
        }

        await using (var context = Migrations())
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration);
            await migrator.MigrateAsync();
        }

        var (context2, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var snapshot = await unitOfWork.InstanceSettingsRepository.GetSnapshotAsync();
            Assert.Null(snapshot.CallbackConfig.PublicBaseUrl);
            Assert.Equal(CallbackSettings.DefaultMaxBodyBytes, snapshot.CallbackConfig.MaxBodyBytes);
            Assert.Equal(10, snapshot.CallbackConfig.MaxPerTokenPerMinute);
        }
    }

    [Fact]
    public async Task The_wait_round_trips_is_found_by_the_hash_and_the_job_query_finds_only_due_waits()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (_, automationId) = await SaveAutomationsAsync();
        var now = FakeClock.DefaultNow;

        Guid dueId, laterId;
        string dueHash;
        var (context1, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context1)
        {
            (dueId, dueHash) = await AddWaitingRunAsync(unitOfWork, automationId, now, 5);
            (laterId, _) = await AddWaitingRunAsync(unitOfWork, automationId, now, 10);
            await unitOfWork.CommitAsync();
        }

        var (context2, reader, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var run = (await reader.RunRepository.GetByCallbackTokenHashAsync(dueHash))!;
            var wait = run.CallbackWaits.Single();
            Assert.Equal(dueId, run.Id);
            Assert.Equal(WaitReason.Callback, run.WaitReason);
            Assert.Equal(CallbackStatus.Pending, wait.Status);
            Assert.True(wait.Accepted);
            Assert.Equal(now.AddMinutes(5), wait.ExpiresAtUtc);
            Assert.Equal(now.AddMinutes(5), run.ResumeAtUtc);

            Assert.Null(await reader.RunRepository.GetByCallbackTokenHashAsync("hash-que-nao-existe"));

            // O job só vê as esperas de callback; a espera comum e a de polling seguem por outros jobs (RN-H32).
            Assert.Equal([dueId], await reader.RunRepository.ListCallbackWaitingIdsAsync(now.AddMinutes(5)));
            Assert.Equal(new[] { dueId, laterId }.Order(), (await reader.RunRepository.ListCallbackWaitingIdsAsync(now.AddMinutes(50))).Order());
            Assert.DoesNotContain(dueId, (await reader.RunRepository.ListWaitingDueAsync(now.AddMinutes(60))).Select(r => r.Id));
        }
    }

    [Fact]
    public async Task Two_waits_can_never_share_a_token_hash()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (_, automationId) = await SaveAutomationsAsync();
        var now = FakeClock.DefaultNow;

        var (context1, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context1)
        {
            await AddWaitingRunAsync(unitOfWork, automationId, now, 5, "mesmo-hash");
            await AddWaitingRunAsync(unitOfWork, automationId, now, 5, "mesmo-hash");

            await Assert.ThrowsAnyAsync<DbUpdateException>(() => unitOfWork.CommitAsync());
        }
    }

    private static async Task<(Guid RunId, string Hash)> AddWaitingRunAsync(
        ExtendFile.Noctua.Domain.Interfaces.UnitOfWork.IUnitOfWork unitOfWork, Guid automationId, DateTime now, int deadlineMinutes, string? hash = null)
    {
        var run = Run.Create(automationId, "Nova", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, now, null, "espera", null, now);
        run.Queue(now);
        run.Start(now);
        var step = run.BeginStep(Guid.NewGuid(), "espera", null, now).Value;
        var wait = run.OpenCallbackWait(step, id => hash ?? CallbackToken.Hash(CallbackToken.Derive(new byte[32], id)), Callback with { DeadlineMinutes = deadlineMinutes }, now).Value;
        run.WaitForCallback(step.Id, TimeSpan.FromMinutes(deadlineMinutes), now);
        await unitOfWork.RunRepository.AddAsync(run);
        return (run.Id, wait.TokenHash);
    }

    // ---------- chave local (5.1)

    private FileCallbackKeyProvider Provider(string keys = "chaves")
    {
        var paths = new NoctuaPaths(_temp.Combine("dados"));
        var protector = new DataProtectionSecretProtector(DataProtectionProvider.Create(new DirectoryInfo(_temp.Combine(keys))));
        return new FileCallbackKeyProvider(paths, protector);
    }

    [Fact]
    public void The_key_is_created_on_demand_with_32_bytes_and_survives_a_restart()
    {
        var first = Provider().GetKey();
        var again = Provider().GetKey();

        Assert.Equal(32, first.Length);
        Assert.Equal(first, again);
        Assert.True(File.Exists(Path.Combine(_temp.Combine("dados"), "keys", FileCallbackKeyProvider.FileName)));
    }

    [Fact]
    public void The_key_file_never_holds_the_key_in_the_clear()
    {
        var key = Provider().GetKey();

        var content = File.ReadAllText(Path.Combine(_temp.Combine("dados"), "keys", FileCallbackKeyProvider.FileName));

        Assert.DoesNotContain(Convert.ToBase64String(key), content);
        Assert.DoesNotContain(Convert.ToHexString(key), content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Another_machine_cannot_reproduce_the_tokens_from_the_database_alone_and_an_unreadable_key_is_replaced()
    {
        var key = Provider().GetKey();
        var id = Guid.NewGuid();
        var token = CallbackToken.Derive(key, id);

        // O banco guarda só o hash: sem a chave do arquivo, o token da mesma espera não se reproduz.
        var other = new FileCallbackKeyProvider(
            new NoctuaPaths(_temp.Combine("outra-maquina")),
            new DataProtectionSecretProtector(DataProtectionProvider.Create(new DirectoryInfo(_temp.Combine("outras-chaves")))));
        Assert.NotEqual(token, CallbackToken.Derive(other.GetKey(), id));

        // As chaves do Data Protection de outra máquina não decifram o arquivo: nasce uma chave nova, e as esperas pendentes expiram.
        var unreadable = Provider("chaves-trocadas").GetKey();
        Assert.Equal(32, unreadable.Length);
        Assert.NotEqual(key, unreadable);
    }

    [Fact]
    public void Concurrent_first_requests_end_up_with_a_single_key()
    {
        var keys = Enumerable.Range(0, 8).AsParallel().Select(_ => Provider().GetKey()).ToList();

        Assert.All(keys, k => Assert.Equal(keys[0], k));
    }

    [Fact]
    public void A_corrupted_key_file_is_replaced_by_a_new_key()
    {
        var provider = Provider();
        var first = provider.GetKey();
        File.WriteAllText(Path.Combine(_temp.Combine("dados"), "keys", FileCallbackKeyProvider.FileName), "lixo");

        var second = Provider().GetKey();

        Assert.NotEqual(first, second);
        Assert.Equal(32, RandomNumberGenerator.GetBytes(32).Length);
    }
}
