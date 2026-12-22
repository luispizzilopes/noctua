using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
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

/// <summary>A origem da retomada e a marca de reaproveitamento no SQLite real, com as migrations aplicadas de verdade (RN-E13, RN-E14).</summary>
public class RunResumePersistenceTests : IDisposable
{
    private const string PreviousMigration = "20261222010635_AddApprovalPolicy";

    private static readonly AutomationDocument Linear = Doc(steps: [Step("pesquisa", links: [Link("plano")]), Step("plano")]);

    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private AppDbContext Migrations()
        => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(DatabaseInitializer.BuildConnectionString(DatabasePath)).Options);

    /// <summary>Uma execução terminada e, se pedido, a retomada dela a partir do "plano".</summary>
    private async Task<(Guid Original, Guid? Resumed)> SaveAsync(bool resume)
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var automation = Create(Linear);
            await unitOfWork.AutomationRepository.AddAsync(automation);
            await unitOfWork.CommitAsync();

            var original = Run.Create(automation.Id, "Retomada", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, Now,
                new Dictionary<string, string> { ["tema"] = "financas" }, "pesquisa", null, Now);
            original.Queue(Now);
            original.Start(Now);
            var research = original.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
            original.CompleteStep(research.Id, StepRunState.Succeeded, new StepOutput("achei"), null, Now,
                new StepRunDetails(EffectiveModel: "opus", Usage: new StepUsage(10, 20, 30, 0, 0, 1m)));
            var plan = original.BeginStep(Guid.NewGuid(), "plano", null, Now.AddMinutes(1)).Value;
            original.CompleteStep(plan.Id, StepRunState.Succeeded, new StepOutput("plano"), null, Now.AddMinutes(1));
            original.Finish(RunState.Completed, null, Now.AddMinutes(2));
            await unitOfWork.RunRepository.AddAsync(original);

            Run? resumed = null;
            if (resume)
            {
                resumed = Run.CreateResumed(original, Linear, "plano", "foque em acessibilidade", new Dictionary<string, string> { ["tema"] = "saude" },
                    AutomationPriority.Normal, Now, Now).Value;
                await unitOfWork.RunRepository.AddAsync(resumed);
            }

            await unitOfWork.CommitAsync();
            return (original.Id, resumed?.Id);
        }
    }

    [Fact]
    public async Task The_resume_origin_and_the_reuse_mark_round_trip_through_the_migrated_database()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (originalId, resumedId) = await SaveAsync(resume: true);

        var (context2, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var resumed = (await unitOfWork.RunRepository.GetByIdAsync(resumedId!.Value))!;

            Assert.Equal(
                new ResumeOrigin(originalId, "plano", "foque em acessibilidade", new Dictionary<string, string> { ["tema"] = "saude" }),
                resumed.ResumeOrigin);
            var reused = Assert.Single(resumed.StepRuns);
            Assert.Equal((StepRunState.Reused, originalId, "achei"), (reused.State, reused.ReusedFromRunId, reused.Output!.Summary));
            Assert.Null(reused.Details!.Usage);
        }
    }

    [Fact]
    public async Task Runs_that_existed_before_the_migration_load_without_origin_and_without_reuse_mark()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (originalId, _) = await SaveAsync(resume: false);

        // Volta para antes da migration (as colunas somem) e aplica de novo: a execução antiga continua legível.
        await using (var context = Migrations())
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration);
            await migrator.MigrateAsync();
        }

        var (context2, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var original = (await unitOfWork.RunRepository.GetByIdAsync(originalId))!;

            Assert.Null(original.ResumeOrigin);
            Assert.All(original.StepRuns, s => Assert.Null(s.ReusedFromRunId));
            Assert.Equal(["pesquisa", "plano"], original.StepRuns.OrderBy(s => s.StartedAtUtc).Select(s => s.StepKey));
            Assert.NotNull(original.StepRuns.First(s => s.StepKey == "pesquisa").Details!.Usage);
        }
    }
}
