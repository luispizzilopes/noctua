using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Run com StepRuns no SQLite real em arquivo temporário.</summary>
public class RunPersistenceTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private async Task<Guid> SaveAutomationAsync()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var automation = Create();
            await unitOfWork.AutomationRepository.AddAsync(automation);
            await unitOfWork.CommitAsync();
            return automation.Id;
        }
    }

    [Fact]
    public async Task Run_round_trips_with_its_step_runs_and_json_columns()
    {
        var automationId = await SaveAutomationAsync();
        Guid runId;
        var stepId = Guid.NewGuid();

        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var run = Run.Create(automationId, "Novas features", 1, "{\"snapshotSchema\":1}", TriggerKind.Manual, true,
                AutomationPriority.High, Now, new Dictionary<string, string> { ["app"] = "Kerdos" }, "pesquisa", RepoId, Now);
            run.Queue(Now);
            run.Start(Now.AddMinutes(5));
            var first = run.BeginStep(stepId, "pesquisa", null, Now).Value;
            run.CompleteStep(first.Id, StepRunState.Failed, null, new StepFailure(FailureKind.UsageLimit, "limite", Now.AddHours(1)), Now);
            var second = run.BeginStep(stepId, "pesquisa", null, Now).Value;
            run.CompleteStep(second.Id, StepRunState.Succeeded, new StepOutput("achei 3", "{\"itens\":[\"a\"]}"), null, Now);
            run.AddPartialChanges(["a.cs", "branch noctua/x"]);
            await unitOfWork.RunRepository.AddAsync(run);
            await unitOfWork.CommitAsync();
            runId = run.Id;
        }

        var (context2, unitOfWork2, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var loaded = await unitOfWork2.RunRepository.GetByIdAsync(runId);

            Assert.NotNull(loaded);
            Assert.Equal(RunState.Running, loaded.State);
            Assert.Equal("Novas features", loaded.AutomationName);
            Assert.Equal("{\"snapshotSchema\":1}", loaded.DefinitionSnapshotJson);
            Assert.True(loaded.IsTest);
            Assert.Equal(AutomationPriority.High, loaded.Priority);
            Assert.Equal("Kerdos", loaded.Variables["app"]);
            Assert.Equal(RepoId, loaded.NextWorkspaceId);
            Assert.Equal(["a.cs", "branch noctua/x"], loaded.PartialChanges);
            Assert.Equal(Now.AddMinutes(5), loaded.StartedAtUtc);
            Assert.Equal(DateTimeKind.Utc, loaded.StartedAtUtc!.Value.Kind);
            Assert.True(loaded.WasDelayed);

            Assert.Equal(2, loaded.StepRuns.Count);
            var failed = loaded.StepRuns.Single(s => s.Attempt == 1);
            Assert.Equal(StepRunState.Failed, failed.State);
            Assert.Equal(FailureKind.UsageLimit, failed.Failure!.Kind);
            Assert.Equal(Now.AddHours(1), failed.Failure.RetryAfterUtc);
            var succeeded = loaded.StepRuns.Single(s => s.Attempt == 2);
            Assert.Equal("achei 3", succeeded.Output!.Summary);
            Assert.Equal("{\"itens\":[\"a\"]}", succeeded.Output.FieldsJson);
            Assert.Equal(stepId, succeeded.StepId);
        }
    }

    [Fact]
    public async Task Saving_a_changed_run_increments_its_version_and_keeps_children()
    {
        var automationId = await SaveAutomationAsync();
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var run = Run.Create(automationId, "x", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, Now, null, "a", null, Now);
            await unitOfWork.RunRepository.AddAsync(run);
            await unitOfWork.CommitAsync();

            run.Queue(Now);
            await unitOfWork.CommitAsync();
            run.Start(Now);
            run.BeginStep(Guid.NewGuid(), "a", null, Now);
            await unitOfWork.CommitAsync();

            Assert.Equal(3, run.Version);
        }

        var (context2, unitOfWork2, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
            Assert.Single((await unitOfWork2.RunRepository.ListByStateAsync(RunState.Running)).Single().StepRuns);
    }

    [Fact]
    public async Task Listing_filters_by_state_period_automation_and_paginates_newest_first()
    {
        var automationId = await SaveAutomationAsync();
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            for (var day = 0; day < 5; day++)
            {
                var at = Now.AddDays(-day);
                var run = Run.Create(automationId, "x", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, at, null, "a", null, at);
                run.Queue(at);
                run.Start(at);
                run.Finish(day % 2 == 0 ? RunState.Failed : RunState.Completed, null, at);
                await unitOfWork.RunRepository.AddAsync(run);
            }

            await unitOfWork.CommitAsync();

            var failedLastWeek = await unitOfWork.RunRepository.ListAsync(
                new RunFilter(automationId, RunState.Failed, Now.AddDays(-3), Now.AddDays(1)), new PaginationParams());
            var firstPage = await unitOfWork.RunRepository.ListAsync(new RunFilter(), new PaginationParams { Page = 1, PageSize = 2 });
            var thirdPage = await unitOfWork.RunRepository.ListAsync(new RunFilter(), new PaginationParams { Page = 3, PageSize = 2 });

            Assert.Equal(2, failedLastWeek.TotalCount);
            Assert.All(failedLastWeek.Items, r => Assert.Equal(RunState.Failed, r.State));
            Assert.Equal(5, firstPage.TotalCount);
            Assert.Equal(3, firstPage.TotalPages);
            Assert.Equal([Now, Now.AddDays(-1)], firstPage.Items.Select(r => r.StartedAtUtc!.Value));
            Assert.Single(thirdPage.Items);
        }
    }

    [Fact]
    public async Task Recent_outcomes_ignore_tests_and_runs_that_did_not_run_to_the_end()
    {
        var automationId = await SaveAutomationAsync();
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            async Task Add(RunState state, bool test, int minute)
            {
                var at = Now.AddMinutes(minute);
                var run = Run.Create(automationId, "x", 1, null, TriggerKind.Manual, test, AutomationPriority.Normal, at, null, "a", null, at);
                run.Queue(at);
                run.Start(at);
                if (state is RunState.Cancelled) run.Cancel("x", at);
                else run.Finish(state, null, at);
                await unitOfWork.RunRepository.AddAsync(run);
            }

            await Add(RunState.Failed, false, 1);
            await Add(RunState.Cancelled, false, 2);
            await Add(RunState.Failed, true, 3);
            await Add(RunState.Completed, false, 4);
            await unitOfWork.CommitAsync();

            var recent = await unitOfWork.RunRepository.GetRecentOutcomesAsync(automationId, 5);

            Assert.Equal([RunState.Completed, RunState.Failed], recent);
        }
    }

    [Fact]
    public async Task Cascade_data_round_trips_approvals_items_versions_evaluations_and_the_item_cursor()
    {
        var automationId = await SaveAutomationAsync();
        Guid runId;
        Guid sourceId;

        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context)
        {
            var run = Run.Create(automationId, "Novas features", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, Now, null, "pesquisa", null, Now);
            run.Queue(Now);
            run.Start(Now);
            var source = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
            sourceId = source.Id;
            run.CompleteStep(source.Id, StepRunState.Succeeded, new StepOutput("plano", "{\"plano\":\"a\"}"), null, Now);
            run.RecordEvaluations(source.Id, [new EvaluationRecord(0, ConditionKind.NaturalLanguage, true, "o Claude respondeu sim")], Now);
            run.BeginRepeat("implementar", ["a", "b", "c"], 2);
            run.CompleteCurrentItem("PR da a", "{\"link_pr\":\"https://x/1\"}");
            run.AdvanceItem();
            run.RequestApproval(source.Id, "implementar", Now.AddHours(24), Now);
            run.WarnApprovalExpiring(Now.AddHours(23));
            run.RejectAndRedo("faltou orçamento", 3, null, Now);
            run.Start(Now);
            var redone = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
            run.CompleteStep(redone.Id, StepRunState.Succeeded, new StepOutput("plano v2"), null, Now);
            run.RequestApproval(redone.Id, "implementar", Now.AddHours(24), Now);
            run.Approve(new StepOutput("plano editado", "{}"), Now);
            await unitOfWork.RunRepository.AddAsync(run);
            await unitOfWork.CommitAsync();
            runId = run.Id;
        }

        var (context2, unitOfWork2, _) = TestFactories.UnitOfWork(DatabasePath);
        using (context2)
        {
            var loaded = (await unitOfWork2.RunRepository.GetByIdAsync(runId))!;

            Assert.Equal(("implementar", 1), (loaded.ActiveRepeatStepKey, loaded.NextItemIndex));
            Assert.Equal([ItemRunState.Succeeded, ItemRunState.Running, ItemRunState.NotProcessed], loaded.ItemRuns.OrderBy(i => i.Index).Select(i => i.State));
            Assert.Equal("PR da a", loaded.ItemRuns.Single(i => i.Index == 0).Summary);

            var rejected = loaded.Approvals.Single(a => a.Decision == ApprovalDecision.RejectedRedo);
            Assert.Equal(("pesquisa", "faltou orçamento", true), (rejected.SourceStepKey, rejected.Comment, rejected.WarnedAtUtc is not null));
            Assert.Equal(ApprovalDecision.Approved, loaded.Approvals.Single(a => a.Decision == ApprovalDecision.Approved).Decision);

            var versions = loaded.OutputVersions.OrderBy(v => v.Version).ToList();
            Assert.Equal([(1, false, "plano v2"), (2, true, "plano editado")], versions.Select(v => (v.Version, v.Edited, v.Output.Summary)));

            var evaluation = Assert.Single(loaded.ConditionEvaluations);
            Assert.Equal((sourceId, 0, ConditionKind.NaturalLanguage, true, "o Claude respondeu sim"),
                (evaluation.StepRunId, evaluation.LinkIndex, evaluation.Kind, evaluation.Result, evaluation.Reason));

            Assert.Equal([0, 1], loaded.StepRuns.OrderBy(s => s.StartedAtUtc).ThenBy(s => s.Revision).Select(s => s.Revision));
        }
    }
}
