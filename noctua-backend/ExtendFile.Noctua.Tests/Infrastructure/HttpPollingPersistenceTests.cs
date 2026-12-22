using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>A definição de polling, a espera da etapa e o histórico das consultas no SQLite real, com as migrations aplicadas de verdade (RN-H21 a RN-H24).</summary>
public class HttpPollingPersistenceTests : IDisposable
{
    private const string PreviousMigration = "20261222145622_AddHttpStepToSteps";

    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private AppDbContext Migrations()
        => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(DatabaseInitializer.BuildConnectionString(DatabasePath)).Options);

    private static readonly StepPolling Polling = new(
        new StepHttp(HttpVerb.Post, "https://api.exemplo.com/jobs", [new HttpPair("Authorization", "Bearer {segredos.T}")], []),
        new StepHttp(HttpVerb.Get, "https://api.exemplo.com/jobs/{requisicao.corpo.id}", [], []),
        [Condition.OnField("corpo.status", ConditionOperator.Equals, "done")],
        [Condition.OnField("corpo.status", ConditionOperator.Equals, "failed")],
        15, PollBackoff.Exponential, 90, 40, 3, PollOnExpire.Continue);

    private async Task<(Guid Free, Guid Polling)> SaveAutomationsAsync()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var free = Create(Doc("Antiga", steps: [Step("pesquisa")]));
            var polling = Create(Doc("Nova", steps: [Step("espera", instruction: "", type: ActionType.HttpPolling) with { Polling = Polling }]));
            await unitOfWork.AutomationRepository.AddAsync(free);
            await unitOfWork.AutomationRepository.AddAsync(polling);
            await unitOfWork.CommitAsync();
            return (free.Id, polling.Id);
        }
    }

    private async Task<(StepPolling? Free, StepPolling? Polling)> LoadAsync(Guid free, Guid polling)
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var old = await unitOfWork.AutomationRepository.GetByIdAsync(free);
            var modern = await unitOfWork.AutomationRepository.GetByIdAsync(polling);
            return (old!.Steps.Single().Polling, modern!.Steps.Single().Polling);
        }
    }

    [Fact]
    public async Task The_definition_round_trips_and_old_and_new_automations_live_in_the_same_database()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (free, polling) = await SaveAutomationsAsync();

        var loaded = await LoadAsync(free, polling);

        Assert.Null(loaded.Free);
        Assert.Equal(Polling.Initial!.Url, loaded.Polling!.Initial!.Url);
        Assert.Equal(Polling.Poll.Url, loaded.Polling.Poll.Url);
        Assert.Equal(Polling.Success, loaded.Polling.Success);
        Assert.Equal(Polling.Failure, loaded.Polling.Failure);
        Assert.Equal(15, loaded.Polling.IntervalSeconds);
        Assert.Equal(PollBackoff.Exponential, loaded.Polling.Backoff);
        Assert.Equal(90, loaded.Polling.DeadlineMinutes);
        Assert.Equal(40, loaded.Polling.MaxAttempts);
        Assert.Equal(3, loaded.Polling.MaxConsecutiveFailures);
        Assert.Equal(PollOnExpire.Continue, loaded.Polling.OnExpire);
    }

    [Fact]
    public async Task Rows_saved_before_the_migration_survive_it_and_the_new_columns_start_empty()
    {
        await using (var context = Migrations())
            await context.GetService<IMigrator>().MigrateAsync();
        var (free, polling) = await SaveAutomationsAsync();

        // Volta e avança: as linhas existentes continuam e as colunas novas recebem os padrões.
        await using (var context = Migrations())
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(PreviousMigration);
            await migrator.MigrateAsync();
        }

        var loaded = await LoadAsync(free, polling);
        Assert.Null(loaded.Free);
        Assert.Null(loaded.Polling);
    }

    [Fact]
    public async Task The_wait_state_the_attempts_and_the_wait_reason_round_trip_and_the_job_query_finds_only_due_polls()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var (_, automationId) = await SaveAutomationsAsync();
        var now = FakeClock.DefaultNow;

        Guid dueId, laterId, delayId;
        var (context1, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context1)
        {
            dueId = await AddWaitingRunAsync(unitOfWork, automationId, now, now.AddSeconds(30), WaitReason.Polling);
            laterId = await AddWaitingRunAsync(unitOfWork, automationId, now, now.AddMinutes(10), WaitReason.Polling);
            delayId = await AddWaitingRunAsync(unitOfWork, automationId, now, now.AddSeconds(30), WaitReason.Delay);
            await unitOfWork.CommitAsync();
        }

        var (context2, reader, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var run = (await reader.RunRepository.GetByIdAsync(dueId))!;
            var step = run.StepRuns.Single();
            Assert.Equal(RunState.Waiting, run.State);
            Assert.Equal(WaitReason.Polling, run.WaitReason);
            Assert.Equal(PollPhase.Polling, step.Poll!.Phase);
            Assert.Equal(1, step.Poll.Attempts);
            Assert.Equal(now.AddSeconds(30), step.Poll.NextPollAtUtc);
            var attempt = Assert.Single(run.PollAttempts);
            Assert.Equal(1, attempt.Number);
            Assert.Equal(200, attempt.HttpStatus);
            Assert.Equal(PollAttemptResult.NoDecision, attempt.Result);
            Assert.Equal("200: {}", attempt.Summary);

            // O job só vê as esperas de polling vencidas; a espera comum segue pelo outro job (RN-H23).
            Assert.Equal([dueId], await reader.RunRepository.ListPollDueIdsAsync(now.AddSeconds(31)));
            Assert.Empty(await reader.RunRepository.ListPollDueIdsAsync(now));
            Assert.Equal([delayId], (await reader.RunRepository.ListWaitingDueAsync(now.AddMinutes(11))).Select(r => r.Id).Where(id => id == delayId));
            Assert.DoesNotContain(laterId, (await reader.RunRepository.ListWaitingDueAsync(now.AddMinutes(11))).Select(r => r.Id));
            Assert.DoesNotContain(dueId, (await reader.RunRepository.ListWaitingDueAsync(now.AddMinutes(11))).Select(r => r.Id));
        }
    }

    private static async Task<Guid> AddWaitingRunAsync(
        ExtendFile.Noctua.Domain.Interfaces.UnitOfWork.IUnitOfWork unitOfWork, Guid automationId, DateTime now, DateTime resumeAt, WaitReason reason)
    {
        var run = Run.Create(automationId, "Nova", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, now, null, "espera", null, now);
        run.Queue(now);
        run.Start(now);
        var step = run.BeginStep(Guid.NewGuid(), "espera", null, now).Value;
        if (reason == WaitReason.Polling)
        {
            var state = PollState.Start with { Phase = PollPhase.Polling, Attempts = 1, DeadlineAtUtc = now.AddHours(1), LastPollEndedAtUtc = now, InitialResponse = """{"status":200}""" };
            run.WaitForPoll(step.Id, new PollReport(state, new PollAttemptRecord(now, 12, 200, PollAttemptResult.NoDecision, "200: {}")), resumeAt, now);
        }
        else
        {
            run.WaitUntil(resumeAt, now);
        }

        await unitOfWork.RunRepository.AddAsync(run);
        return run.Id;
    }
}
