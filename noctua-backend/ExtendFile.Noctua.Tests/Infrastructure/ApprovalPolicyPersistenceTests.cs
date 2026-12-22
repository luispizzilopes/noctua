using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>A política de aprovação no SQLite real, com as migrations aplicadas de verdade (RN-S26, RN-S28).</summary>
public class ApprovalPolicyPersistenceTests : IDisposable
{
    private const string PreviousMigration = "20261217181901_AddEmailStep";

    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private AppDbContext Migrations()
        => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(DatabaseInitializer.BuildConnectionString(DatabasePath)).Options);

    private async Task<(Guid AutomationId, Guid RunId)> SaveAsync()
    {
        var follow = new ApprovalPolicy(ExpiryAction.Continue, 5);
        var document = Doc(steps:
        [
            Step("pesquisa", links: [new LinkDocument("plano", RequiresApproval: true, ApprovalPolicy: follow)]),
            Step("plano", type: ActionType.WebResearch)
        ]);

        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var automation = Create(document);
            await unitOfWork.AutomationRepository.AddAsync(automation);
            await unitOfWork.CommitAsync();

            var run = Run.Create(automation.Id, "Aprovação", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, Now, null, "pesquisa", null, Now);
            run.Queue(Now);
            run.Start(Now);
            var step = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
            run.CompleteStep(step.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);
            run.RequestApproval(step.Id, "plano", Now.AddHours(24), Now, follow);
            run.ExtendApproval(TimeSpan.FromHours(1), Now);
            await unitOfWork.RunRepository.AddAsync(run);
            await unitOfWork.CommitAsync();
            return (automation.Id, run.Id);
        }
    }

    private async Task<(ApprovalPolicy Link, ExpiryAction OnExpire, int Max, int Count)> LoadAsync(Guid automationId, Guid runId)
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var automation = await unitOfWork.AutomationRepository.GetByIdAsync(automationId);
            var run = await unitOfWork.RunRepository.GetByIdAsync(runId);
            var approval = run!.Approvals.Single();
            return (automation!.Links.Single().ApprovalPolicy, approval.OnExpire, approval.MaxExtensions, approval.ExtensionCount);
        }
    }

    [Fact]
    public async Task The_policy_and_the_extensions_round_trip_through_the_migrated_database()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (automationId, runId) = await SaveAsync();

        var loaded = await LoadAsync(automationId, runId);

        Assert.Equal(new ApprovalPolicy(ExpiryAction.Continue, 5), loaded.Link);
        Assert.Equal((ExpiryAction.Continue, 5, 1), (loaded.OnExpire, loaded.Max, loaded.Count));
    }

    [Fact]
    public async Task Data_that_existed_before_the_migration_gets_expire_with_three_extensions()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (automationId, runId) = await SaveAsync();

        // Volta para antes da migration (as colunas somem) e aplica de novo: as linhas existentes recebem os valores padrão.
        await using (var context = Migrations())
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration);
            await migrator.MigrateAsync();
        }

        var loaded = await LoadAsync(automationId, runId);

        Assert.Equal(ApprovalPolicy.Default, loaded.Link);
        Assert.Equal((ExpiryAction.Expire, 3, 0), (loaded.OnExpire, loaded.Max, loaded.Count));
    }
}
