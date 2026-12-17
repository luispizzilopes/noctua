using ExtendFile.Noctua.Application.Modules.Execution.Delivery;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using static ExtendFile.Noctua.Tests.Support.RunTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Application.Execution;

/// <summary>Resultado final (RN-E02), chave de deduplicação (RN-K10) e o que cada modo de criação de tarefas decide (RN-K03 a RN-K06).</summary>
public class ResultDeliveryUnitTests
{
    private static readonly DateTime T = new(2026, 12, 16, 1, 0, 0, DateTimeKind.Utc);

    // ---------- montagem

    private static StepRunDetails Details(
        string? model = "claude-sonnet-5-5", StepArtifacts? artifacts = null, BlockedAction[]? blocked = null, long tokens = 100, bool unrestricted = false)
        => new(model, null, unrestricted, new StepUsage(1000, tokens, tokens / 2, 0, 0, null), blocked, artifacts);

    private static StepRun Complete(Run run, string key, StepRunState state, string? summary, StepRunDetails? details, int? itemIndex = null, StepFailure? failure = null)
    {
        var stepRun = run.BeginStep(Guid.NewGuid(), key, itemIndex, T).Value;
        run.CompleteStep(stepRun.Id, state, summary is null ? null : new StepOutput(summary), failure, T.AddMinutes(1), details);
        return stepRun;
    }

    private static Run Running()
    {
        var run = NewRun(scheduledAt: T);
        run.Queue(T);
        run.Start(T);
        return run;
    }

    [Fact]
    public void The_result_of_research_plan_and_pr_has_the_steps_artifacts_models_duration_and_usage()
    {
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "Achei 3 features.", Details(artifacts: new StepArtifacts([], ["https://exemplo.com/a"])));
        Complete(run, "plano", StepRunState.Succeeded, "Plano em 3 passos.", Details(model: "claude-opus-5-5", artifacts: new StepArtifacts(["plano.md"], [])));
        Complete(run, "codigo", StepRunState.Succeeded, "Abri o PR #42.", Details(
            blocked: [new BlockedAction("WebSearch", "novidades")],
            artifacts: new StepArtifacts(["feature.txt"], [], "noctua/kerdos/2026-12-16-0100", "https://github.com/acme/kerdos/pull/42")));
        run.Finish(RunState.Completed, null, T.AddMinutes(10));

        var result = RunResultAssembler.Assemble(run, T.AddMinutes(10));

        Assert.Equal((RunState.Completed, false, false), (result.State, result.IsTest, result.Unrestricted));
        Assert.Equal(["pesquisa", "plano", "codigo"], result.Steps.Select(s => s.StepKey));
        Assert.Equal(["Achei 3 features.", "Plano em 3 passos.", "Abri o PR #42."], result.Steps.Select(s => s.Summary));
        Assert.Equal(["claude-sonnet-5-5", "claude-opus-5-5"], result.Models);
        Assert.Equal(TimeSpan.FromMinutes(10).TotalMilliseconds, result.DurationMs);

        Assert.Contains(result.Artifacts, a => a is { Kind: ResultArtifactKind.PullRequest, Target: "https://github.com/acme/kerdos/pull/42", StepKey: "codigo" });
        Assert.Contains(result.Artifacts, a => a is { Kind: ResultArtifactKind.Branch, Target: "noctua/kerdos/2026-12-16-0100" });
        Assert.Contains(result.Artifacts, a => a is { Kind: ResultArtifactKind.File, Target: "plano.md" });
        Assert.Contains(result.Artifacts, a => a is { Kind: ResultArtifactKind.Link, Target: "https://exemplo.com/a" });

        Assert.Equal(300, result.Usage!.InputTokens);
        Assert.Equal(150, result.Usage.OutputTokens);
        var blocked = Assert.Single(result.BlockedActions);
        Assert.Equal(("codigo", "WebSearch", "novidades"), (blocked.StepKey, blocked.Tool, blocked.Target));
    }

    [Fact]
    public void Unprocessed_items_the_test_late_and_unrestricted_marks_and_the_reason_are_in_the_result()
    {
        var run = NewRun(isTest: true, scheduledAt: T.AddMinutes(-30));
        run.Queue(T);
        run.Start(T);
        Complete(run, "implementar", StepRunState.Succeeded, "ok", Details(unrestricted: true), itemIndex: 0);
        run.BeginRepeat("implementar", ["a", "b", "c", "d"], 1);
        run.Finish(RunState.CompletedWithoutAction, "nenhuma condição verdadeira após Pesquisa", T.AddMinutes(2));

        var result = RunResultAssembler.Assemble(run, T.AddMinutes(2));

        Assert.True(result.IsTest);
        Assert.True(result.WasDelayed);
        Assert.True(result.Unrestricted);
        Assert.Equal("nenhuma condição verdadeira após Pesquisa", result.Reason);
        Assert.Equal(["b", "c", "d"], result.UnprocessedItems.Select(i => i.Value));
    }

    [Fact]
    public void Steps_reused_from_another_run_do_not_count_as_this_runs_work()
    {
        var source = Running();
        Complete(source, "pesquisa", StepRunState.Succeeded, "antiga", Details());
        source.Finish(RunState.Failed, "x", T);
        var rerun = NewRun();
        rerun.ReuseOutputsFrom(source, T);

        var result = RunResultAssembler.Assemble(rerun, T);

        Assert.Empty(result.Steps);
        Assert.Null(result.Usage);
    }

    [Fact]
    public void A_failed_step_keeps_its_failure_message_and_an_unfinished_run_still_assembles()
    {
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Failed, null, null, failure: new StepFailure(FailureKind.Configuration, "não autenticado"));

        var result = RunResultAssembler.Assemble(run, T.AddMinutes(5));

        Assert.Equal(RunState.Running, result.State);
        Assert.Equal("não autenticado", result.Steps.Single().Failure);
        Assert.Null(result.FinishedAtUtc);
        Assert.Equal(TimeSpan.FromMinutes(5).TotalMilliseconds, result.DurationMs);
    }

    // ---------- chave de deduplicação (RN-K10)

    private static TaskArtifact Pr(string url) => new(TaskArtifactKind.PullRequest, "PR", url);
    private static TaskArtifact UrlArtifact(string url) => new(TaskArtifactKind.Link, "link", url);

    [Fact]
    public void The_pull_request_wins_over_the_url_and_the_title()
    {
        var key = TaskDedup.KeyFor("Qualquer título", [UrlArtifact("https://exemplo.com/a"), Pr("https://github.com/acme/kerdos/pull/42/")]);

        Assert.Equal("pr:https://github.com/acme/kerdos/pull/42", key);
    }

    [Fact]
    public void Without_a_pull_request_the_main_url_is_used_ignoring_case_and_trailing_slash()
    {
        Assert.Equal(
            TaskDedup.KeyFor("A", [UrlArtifact("https://Exemplo.com/Feature/")]),
            TaskDedup.KeyFor("Outro título completamente diferente", [UrlArtifact("https://exemplo.com/feature")]));
    }

    [Fact]
    public void A_file_artifact_is_not_a_url_and_falls_back_to_the_title()
        => Assert.StartsWith("title:", TaskDedup.KeyFor("Exportar CSV", [new TaskArtifact(TaskArtifactKind.File, "a", "/tmp/a.md")]));

    [Theory]
    [InlineData("Exportar relatório em PDF", "  exportar   RELATORIO em pdf ")]
    [InlineData("Ação rápida", "acao rapida")]
    [InlineData("Café   com   leite", "cafe com leite")]
    public void Equivalent_titles_normalize_to_the_same_key(string a, string b)
        => Assert.Equal(TaskDedup.KeyFor(a, []), TaskDedup.KeyFor(b, []));

    [Fact]
    public void Different_titles_do_not_collide()
        => Assert.NotEqual(TaskDedup.KeyFor("Exportar PDF", []), TaskDedup.KeyFor("Exportar CSV", []));

    [Fact]
    public void Item_titles_come_from_the_name_field_of_an_object_or_from_the_text()
    {
        Assert.Equal("Modo escuro", TaskContentFactory.ItemTitle("""{"id":1,"nome":"Modo escuro","detalhe":"x"}"""));
        Assert.Equal("Busca global", TaskContentFactory.ItemTitle("  Busca global "));
        Assert.Equal("(item sem texto)", TaskContentFactory.ItemTitle("   "));
        Assert.Equal(TaskContent.TitleMaxLength, TaskContentFactory.ItemTitle(new string('x', 500)).Length);
    }

    // ---------- estratégias

    private static SettingsDocument Settings(
        TaskCreationMode mode, bool noAction = false, ItemSourceDocument? source = null, string? column = null)
        => new(TaskCreationMode: mode, CreateTaskWhenNoAction: noAction, ItemSource: source);

    private static AutomationAggregate Auto(TaskCreationMode mode, bool noAction = false, ItemSourceDocument? source = null, StepDocument[]? steps = null, bool destination = true)
        => Create(Doc(
            steps: steps ?? [Step("pesquisa", fields: [new("features", ReturnFieldType.TextList)], links: [Link("plano")]), Step("plano")],
            settings: Settings(mode, noAction, source), destination: destination));

    private static DeliveryInput Input(Run run, AutomationAggregate automation, DeliveryTriggerKind kind = DeliveryTriggerKind.Finished)
        => new(run, automation, automation.ToDocument(), RunResultAssembler.Assemble(run, T), new DeliveryTrigger(kind), T);

    private static readonly ITaskCreationStrategy PerRun = new PerRunStrategy();
    private static readonly ITaskCreationStrategy PerStep = new PerStepStrategy();
    private static readonly ITaskCreationStrategy PerItem = new PerItemStrategy();
    private static readonly ITaskCreationStrategy OnlyOnExceptions = new OnlyOnExceptionsStrategy();

    private static Run Finished(RunState state, string? reason = null)
    {
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "Achei algo.", Details());
        run.Finish(state, reason, T.AddMinutes(1));
        return run;
    }

    [Theory]
    [InlineData(RunState.Queued, TaskRunState.Running)]
    [InlineData(RunState.Running, TaskRunState.Running)]
    [InlineData(RunState.Waiting, TaskRunState.Running)]
    [InlineData(RunState.AwaitingApproval, TaskRunState.AwaitingApproval)]
    [InlineData(RunState.Completed, TaskRunState.Succeeded)]
    [InlineData(RunState.CompletedWithFailures, TaskRunState.Failed)]
    [InlineData(RunState.Failed, TaskRunState.Failed)]
    [InlineData(RunState.Rejected, TaskRunState.Cancelled)]
    [InlineData(RunState.Expired, TaskRunState.Cancelled)]
    [InlineData(RunState.Cancelled, TaskRunState.Cancelled)]
    [InlineData(RunState.CompletedWithoutAction, TaskRunState.CompletedWithoutAction)]
    public void The_task_shows_the_run_state(RunState runState, TaskRunState expected)
        => Assert.Equal(expected, TaskStates.For(runState));

    [Fact]
    public void A_skipped_run_never_has_a_task_in_any_mode()
    {
        var skipped = NewRun();
        skipped.Skip("execução anterior em andamento", T);

        foreach (var (strategy, mode) in new[] { (PerRun, TaskCreationMode.PerRun), (PerStep, TaskCreationMode.PerStep), (PerItem, TaskCreationMode.PerItem), (OnlyOnExceptions, TaskCreationMode.OnlyOnExceptions) })
        {
            var plan = strategy.Plan(Input(skipped, Auto(mode, source: new ItemSourceDocument("pesquisa", "features"))));

            Assert.Empty(plan.Intents);
        }

        Assert.Null(TaskStates.For(RunState.Skipped));
    }

    // ---- uma por execução

    [Fact]
    public void Per_run_creates_one_task_for_the_whole_run_with_the_summary_so_far()
    {
        var automation = Auto(TaskCreationMode.PerRun);
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "Achei 3 features.", Details());

        var plan = PerRun.Plan(Input(run, automation, DeliveryTriggerKind.StepCompleted));

        var intent = Assert.Single(plan.Intents);
        Assert.Equal(("run", TaskRunState.Running), (intent.LinkKey, intent.State));
        Assert.Contains("Achei 3 features.", intent.Summary);
        Assert.Contains(automation.Name, intent.Title);
        Assert.Equal(automation.Destination, intent.Destination);
    }

    [Fact]
    public void Per_run_always_uses_the_same_key_so_the_same_task_is_updated_as_the_steps_advance()
    {
        var automation = Auto(TaskCreationMode.PerRun);
        var run = Running();
        var first = PerRun.Plan(Input(run, automation, DeliveryTriggerKind.Queued)).Intents.Single();
        Complete(run, "pesquisa", StepRunState.Succeeded, "ok", Details());
        run.Finish(RunState.Completed, null, T);

        var last = PerRun.Plan(Input(run, automation)).Intents.Single();

        Assert.Equal(first.LinkKey, last.LinkKey);
        Assert.Equal(TaskRunState.Succeeded, last.State);
    }

    [Fact]
    public void Completed_without_action_removes_the_task_unless_the_option_is_on()
    {
        var run = Finished(RunState.CompletedWithoutAction, "nenhuma condição verdadeira após Pesquisa");

        var off = PerRun.Plan(Input(run, Auto(TaskCreationMode.PerRun, noAction: false)));
        var on = PerRun.Plan(Input(run, Auto(TaskCreationMode.PerRun, noAction: true)));

        Assert.Empty(off.Intents);
        Assert.Equal(["run"], off.Removals);
        Assert.Equal(TaskRunState.CompletedWithoutAction, on.Intents.Single().State);
        Assert.Contains("nenhuma condição verdadeira", on.Intents.Single().Summary);
        Assert.Empty(on.Removals);
    }

    [Fact]
    public void The_test_label_and_artifacts_do_not_leak_into_the_plan_but_the_pr_does()
    {
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "ok", Details(artifacts: new StepArtifacts([], [], "noctua/x", "https://github.com/acme/kerdos/pull/42")));
        run.Finish(RunState.Completed, null, T);

        var intent = PerRun.Plan(Input(run, Auto(TaskCreationMode.PerRun))).Intents.Single();

        Assert.Contains(intent.Artifacts, a => a is { Kind: TaskArtifactKind.PullRequest, Target: "https://github.com/acme/kerdos/pull/42" });
        Assert.Contains(intent.Artifacts, a => a.Target == "noctua/x");
    }

    [Fact]
    public void Blocked_actions_and_failures_show_in_the_task_summary()
    {
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "ok", Details(blocked: [new BlockedAction("Bash", "npm install")]));
        Complete(run, "plano", StepRunState.Failed, null, null, failure: new StepFailure(FailureKind.Configuration, "sem permissão"));
        run.Finish(RunState.Failed, "sem permissão", T);

        var intent = PerRun.Plan(Input(run, Auto(TaskCreationMode.PerRun))).Intents.Single();

        Assert.Equal(TaskRunState.Failed, intent.State);
        Assert.Contains("Ação bloqueada", intent.Summary);
        Assert.Contains("npm install", intent.Summary);
        Assert.Contains("sem permissão", intent.Summary);
    }

    [Fact]
    public void Without_a_destination_there_is_nothing_to_deliver()
        => Assert.Empty(PerRun.Plan(Input(Finished(RunState.Completed), Auto(TaskCreationMode.PerRun, destination: false))).Intents);

    // ---- uma por etapa

    [Fact]
    public void Per_step_creates_a_task_for_each_concluded_step_and_a_failed_one_only_after_the_run_ends()
    {
        var automation = Auto(TaskCreationMode.PerStep);
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "Achei 3.", Details());
        Complete(run, "plano", StepRunState.Failed, null, null, failure: new StepFailure(FailureKind.Temporary, "rede"));

        var midway = PerStep.Plan(Input(run, automation, DeliveryTriggerKind.StepCompleted)).Intents;
        run.Finish(RunState.Failed, "rede", T);
        var final = PerStep.Plan(Input(run, automation)).Intents;

        Assert.Equal(["step:pesquisa:"], midway.Select(i => i.LinkKey));
        Assert.Equal(["step:pesquisa:", "step:plano:"], final.Select(i => i.LinkKey));
        Assert.Equal([TaskRunState.Succeeded, TaskRunState.Failed], final.Select(i => i.State));
    }

    [Fact]
    public void Per_step_uses_the_destination_of_the_step_when_it_has_one()
    {
        var other = new ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects.DestinationRef(DestinationKind.TodoList, Guid.NewGuid());
        var steps = new[] { Step("pesquisa", links: [Link("ideia")]), Step("ideia") with { DestinationOverride = other } };
        var automation = Auto(TaskCreationMode.PerStep, steps: steps);
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "a", Details());
        Complete(run, "ideia", StepRunState.Succeeded, "b", Details());

        var intents = PerStep.Plan(Input(run, automation)).Intents;

        Assert.Equal(automation.Destination, intents.Single(i => i.LinkKey.StartsWith("step:pesquisa")).Destination);
        Assert.Equal(other, intents.Single(i => i.LinkKey.StartsWith("step:ideia")).Destination);
    }

    [Fact]
    public void Per_step_skips_steps_that_found_nothing_unless_the_option_is_on()
    {
        var run = Running();
        Complete(run, "pesquisa", StepRunState.NothingFound, "nada", Details());

        Assert.Empty(PerStep.Plan(Input(run, Auto(TaskCreationMode.PerStep, noAction: false), DeliveryTriggerKind.StepCompleted)).Intents);
        Assert.Single(PerStep.Plan(Input(run, Auto(TaskCreationMode.PerStep, noAction: true), DeliveryTriggerKind.StepCompleted)).Intents);
    }

    // ---- uma por item

    private static Run WithResearch(params string[] features)
    {
        var run = Running();
        var fields = System.Text.Json.JsonSerializer.Serialize(new { features });
        var stepRun = run.BeginStep(Guid.NewGuid(), "pesquisa", null, T).Value;
        run.CompleteStep(stepRun.Id, StepRunState.Succeeded, new StepOutput("Achei", fields), null, T.AddMinutes(1), Details());
        return run;
    }

    [Fact]
    public void Per_item_creates_one_task_per_item_of_the_chosen_list_field()
    {
        var automation = Auto(TaskCreationMode.PerItem, source: new ItemSourceDocument("pesquisa", "features"));
        var run = WithResearch("Exportar CSV", "Modo escuro", "Busca global");

        var intents = PerItem.Plan(Input(run, automation, DeliveryTriggerKind.StepCompleted)).Intents;

        Assert.Equal(["Exportar CSV", "Modo escuro", "Busca global"], intents.Select(i => i.Title));
        Assert.Equal(["item:pesquisa:0", "item:pesquisa:1", "item:pesquisa:2"], intents.Select(i => i.LinkKey));
        Assert.All(intents, i => Assert.Equal(TaskRunState.Succeeded, i.State));
    }

    [Fact]
    public void Per_item_from_a_field_is_capped_to_avoid_flooding_the_board()
    {
        var automation = Auto(TaskCreationMode.PerItem, source: new ItemSourceDocument("pesquisa", "features"));
        var run = WithResearch(Enumerable.Range(1, 200).Select(i => "feature " + i).ToArray());

        Assert.Equal(PerItemStrategy.MaxItemsFromField, PerItem.Plan(Input(run, automation)).Intents.Count);
    }

    [Fact]
    public void Per_item_with_a_repetition_follows_each_item_and_leaves_unprocessed_ones_out()
    {
        var automation = Auto(TaskCreationMode.PerItem, steps:
        [
            Step("pesquisa", fields: [new("features", ReturnFieldType.TextList)], links: [Link("implementar")]),
            Step("implementar")
        ]);
        var run = Running();
        run.BeginRepeat("implementar", ["a", "b", "c"], 2);
        Complete(run, "implementar", StepRunState.Succeeded, "PR da a", Details(artifacts: new StepArtifacts([], [], "br-a", "https://github.com/x/pull/1")), itemIndex: 0);
        run.CompleteCurrentItem("PR da a", null);
        run.AdvanceItem();
        run.FailCurrentItem("testes quebraram");
        run.AdvanceItem();

        var intents = PerItem.Plan(Input(run, automation)).Intents;

        Assert.Equal(["a", "b"], intents.Select(i => i.Title));
        Assert.Equal([TaskRunState.Succeeded, TaskRunState.Failed], intents.Select(i => i.State));
        Assert.Contains(intents[0].Artifacts, x => x.Kind == TaskArtifactKind.PullRequest);
        Assert.Equal("testes quebraram", intents[1].Summary);
    }

    [Fact]
    public void Per_item_adds_an_exception_task_when_the_run_fails()
    {
        var automation = Auto(TaskCreationMode.PerItem, source: new ItemSourceDocument("pesquisa", "features"));
        var run = WithResearch("A");
        run.Finish(RunState.Failed, "quebrou", T.AddMinutes(2));

        var intents = PerItem.Plan(Input(run, automation)).Intents;

        Assert.Contains(intents, i => i.LinkKey == "run" && i.State == TaskRunState.Failed);
        Assert.Contains(intents, i => i.LinkKey.StartsWith("item:"));
    }

    // ---- só em exceções

    [Fact]
    public void Only_on_exceptions_creates_nothing_for_a_clean_success()
    {
        var run = Finished(RunState.Completed);

        Assert.Empty(OnlyOnExceptions.Plan(Input(run, Auto(TaskCreationMode.OnlyOnExceptions))).Intents);
    }

    [Fact]
    public void Only_on_exceptions_creates_a_task_for_a_failure()
    {
        var run = Finished(RunState.Failed, "quebrou");

        var intent = OnlyOnExceptions.Plan(Input(run, Auto(TaskCreationMode.OnlyOnExceptions))).Intents.Single();

        Assert.Equal(TaskRunState.Failed, intent.State);
    }

    [Fact]
    public void Only_on_exceptions_creates_a_task_for_a_blocked_action_even_when_the_run_succeeds()
    {
        var run = Running();
        Complete(run, "pesquisa", StepRunState.Succeeded, "ok", Details(blocked: [new BlockedAction("WebSearch", null)]));
        run.Finish(RunState.Completed, null, T);

        var intent = OnlyOnExceptions.Plan(Input(run, Auto(TaskCreationMode.OnlyOnExceptions))).Intents.Single();

        Assert.Equal(TaskRunState.Succeeded, intent.State);
        Assert.Contains("Ação bloqueada", intent.Summary);
    }

    [Fact]
    public void Only_on_exceptions_creates_a_task_for_a_pending_approval()
    {
        var run = NewRun();
        ToAwaiting(run);

        var intent = OnlyOnExceptions.Plan(Input(run, Auto(TaskCreationMode.OnlyOnExceptions), DeliveryTriggerKind.ApprovalRequested)).Intents.Single();

        Assert.Equal(TaskRunState.AwaitingApproval, intent.State);
    }

    // ---- aprovação em todos os modos (RN-K06)

    [Fact]
    public void Per_run_shows_a_pending_approval_in_the_same_task()
    {
        var run = NewRun();
        ToAwaiting(run);

        var intent = PerRun.Plan(Input(run, Auto(TaskCreationMode.PerRun), DeliveryTriggerKind.ApprovalRequested)).Intents.Single();

        Assert.Equal(("run", TaskRunState.AwaitingApproval), (intent.LinkKey, intent.State));
    }

    [Theory]
    [InlineData(TaskCreationMode.PerStep)]
    [InlineData(TaskCreationMode.PerItem)]
    public void The_other_modes_add_a_separate_approval_task(TaskCreationMode mode)
    {
        var run = NewRun();
        ToAwaiting(run);

        var intents = (mode == TaskCreationMode.PerStep ? PerStep : PerItem)
            .Plan(Input(run, Auto(mode, source: new ItemSourceDocument("pesquisa", "features")), DeliveryTriggerKind.ApprovalRequested)).Intents;

        var approval = Assert.Single(intents, i => i.LinkKey.StartsWith("approval:"));
        Assert.Equal(TaskRunState.AwaitingApproval, approval.State);
        Assert.Contains("aprovação", approval.Summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_decided_approval_task_follows_the_decision()
    {
        var run = NewRun();
        ToAwaiting(run);
        run.RejectAndEnd("fora do escopo", T);

        var approval = PerStep.Plan(Input(run, Auto(TaskCreationMode.PerStep), DeliveryTriggerKind.ApprovalResolved)).Intents.Single(i => i.LinkKey.StartsWith("approval:"));

        Assert.Equal(TaskRunState.Cancelled, approval.State);
        Assert.Contains("fora do escopo", approval.Summary);
    }

    // ---- conteúdo e recorrência

    [Fact]
    public void Task_content_carries_recurrences_and_keeps_them_when_edited()
    {
        var recurrence = new TaskRecurrence(T, Guid.NewGuid());
        var content = TaskContent.Create("Exportar PDF", "x", TaskRunState.Succeeded, [], T, [], Guid.NewGuid(), Guid.NewGuid(), [recurrence]).Value;

        var edited = content.Edit("Exportar PDF (editado)", "y", [], null, []).Value;

        Assert.Equal([recurrence], edited.Recurrences);
        Assert.NotEqual(content, edited);
    }

    [Fact]
    public void Only_the_latest_fifty_recurrences_are_kept()
    {
        var many = Enumerable.Range(0, 80).Select(i => new TaskRecurrence(T.AddDays(i), null));

        var content = TaskContent.Create("x", null, null, [], null, [], null, null, many).Value;

        Assert.Equal(TaskContent.MaxRecurrences, content.Recurrences.Count);
        Assert.Equal(T.AddDays(79), content.Recurrences[^1].AtUtc);
    }

    // ---- fonte dos itens (RN-K03)

    [Fact]
    public void The_item_source_must_be_a_list_field_of_an_existing_step()
    {
        AutomationAggregate Create(ItemSourceDocument source) => AutomationAggregate.Create(
            Doc(steps: [Step("pesquisa", fields: [new("features", ReturnFieldType.TextList), new("nota", ReturnFieldType.Number)])],
                settings: Settings(TaskCreationMode.PerItem, source: source)), Rules()).Value;

        var missingStep = AutomationAggregate.Create(Doc(settings: Settings(TaskCreationMode.PerItem, source: new ItemSourceDocument("nao", "features"))), Rules());
        var missingField = AutomationAggregate.Create(Doc(settings: Settings(TaskCreationMode.PerItem, source: new ItemSourceDocument("pesquisa", "features"))), Rules());
        var notAList = AutomationAggregate.Create(
            Doc(steps: [Step("pesquisa", fields: [new("nota", ReturnFieldType.Number)])], settings: Settings(TaskCreationMode.PerItem, source: new ItemSourceDocument("pesquisa", "nota"))), Rules());

        Assert.Contains("settings.itemSource.stepKey", missingStep.Errors.Select(e => e.Code));
        Assert.Contains("settings.itemSource.field", missingField.Errors.Select(e => e.Code));
        Assert.Contains("settings.itemSource.field", notAList.Errors.Select(e => e.Code));
        Assert.Equal(("pesquisa", "features"), (Create(new ItemSourceDocument("pesquisa", "features")).ItemSourceStepKey, Create(new ItemSourceDocument("pesquisa", "features")).ItemSourceField));
    }

    [Fact]
    public void Per_item_without_a_repetition_and_without_an_item_source_is_refused_on_activation()
    {
        var automation = AutomationAggregate.Create(Doc(settings: Settings(TaskCreationMode.PerItem)), Rules()).Value;

        var activation = automation.Activate(Activation());

        Assert.True(activation.IsError);
        Assert.Contains(activation.Errors, e => e.Description.Contains("itens"));
    }

    [Fact]
    public void Per_item_is_fine_with_a_repetition_or_with_an_item_source()
    {
        var withRepeat = AutomationAggregate.Create(Doc(
            steps: [Step("pesquisa", fields: [new("features", ReturnFieldType.TextList)], links: [Link("impl")]),
                    Step("impl", repeat: new("pesquisa", "features"))],
            settings: Settings(TaskCreationMode.PerItem)), Rules()).Value;
        var withSource = AutomationAggregate.Create(Doc(
            steps: [Step("pesquisa", fields: [new("features", ReturnFieldType.TextList)])],
            settings: Settings(TaskCreationMode.PerItem, source: new ItemSourceDocument("pesquisa", "features"))), Rules()).Value;

        Assert.False(withRepeat.Activate(Activation()).IsError);
        Assert.False(withSource.Activate(Activation()).IsError);
    }

    [Fact]
    public void The_item_source_round_trips_through_the_document()
    {
        var automation = Auto(TaskCreationMode.PerItem, source: new ItemSourceDocument("pesquisa", "features"));

        Assert.Equal(new ItemSourceDocument("pesquisa", "features"), automation.ToDocument().Settings!.ItemSource);
    }
}
