using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Domain;

public class AutomationCreationTests
{
    private static string[] Codes(AutomationDocument document, AuthoringRules? rules = null)
    {
        var result = AutomationAggregate.Create(document, rules ?? Rules());
        return result.IsError ? result.Errors.Select(e => e.Code).ToArray() : [];
    }

    [Fact]
    public void New_automation_is_a_draft_with_every_default()
    {
        var automation = Create(Doc("  Novas features  "));

        Assert.Equal("Novas features", automation.Name);
        Assert.Equal(AutomationStatus.Draft, automation.Status);
        Assert.Equal(TaskCreationMode.PerRun, automation.TaskCreationMode);
        Assert.Equal(MissedRunPolicy.RunOnce, automation.MissedRunPolicy);
        Assert.Equal(OverlapPolicy.Skip, automation.OverlapPolicy);
        Assert.Equal(AutomationPriority.Normal, automation.Priority);
        Assert.False(automation.CreateTaskWhenNoAction);
        Assert.Null(automation.ApprovalDeadlineHours);
        Assert.Null(automation.MaxRunsPerDay);
        Assert.Equal(0, automation.CurrentVersion);
        Assert.False(automation.EverActivated);
        Assert.Equal(Now, automation.CreatedAtUtc);
    }

    [Fact]
    public void Draft_without_trigger_destination_or_steps_is_saved_and_lists_what_is_missing()
    {
        var automation = Create(Doc(steps: [], triggers: [], destination: false));

        var problems = automation.GetActivationProblems(Activation()).Select(e => e.Code).ToArray();

        Assert.Contains("steps", problems);
        Assert.Contains("triggers", problems);
        Assert.Contains("destination", problems);
    }

    [Fact]
    public void Blank_or_oversized_name_and_description_are_refused()
    {
        Assert.Contains("name", Codes(Doc(" ")));
        Assert.Contains("name", Codes(Doc(new string('a', Defaults.NameMaxLength + 1))));
        Assert.Contains("description", Codes(Doc() with { Description = new string('a', Defaults.DescriptionMaxLength + 1) }));
    }

    [Fact]
    public void Tags_are_trimmed_deduplicated_and_sorted()
    {
        var automation = Create(Doc() with { Tags = [" Kerdos ", "kerdos", "finanças", ""] });

        Assert.Equal(["finanças", "Kerdos"], automation.ToDocument().Tags);
    }

    [Fact]
    public void Variables_follow_the_name_rules_and_are_unique()
    {
        var codes = Codes(Doc(variables: [new("app"), new("App"), new("repo"), new("repo"), new("item")]));

        Assert.Contains("variables[1].name", codes);
        Assert.Contains("variables[3].name", codes);
        Assert.Contains("variables[4].name", codes);
    }

    [Fact]
    public void Step_keys_and_names_must_be_unique_and_well_formed()
    {
        var codes = Codes(Doc(steps:
        [
            Step("pesquisa", "Pesquisa", links: [Link("pesquisa2")]),
            Step("pesquisa2", "pesquisa"),
            Step("Ruim", "Outra")
        ]));

        Assert.Contains("steps[1].name", codes);
        Assert.Contains("steps[2].key", codes);
    }

    [Fact]
    public void Duplicate_step_key_is_a_validation_error_citing_the_second_step()
        => Assert.Contains("steps[1].key", Codes(Doc(steps: [Step("pesquisa", "A", links: [Link("pesquisa")]), Step("pesquisa", "B")])));

    [Fact]
    public void More_steps_than_the_limit_are_refused()
    {
        var steps = Enumerable.Range(0, Defaults.MaxSteps + 1).Select(i => Step($"e{i}")).ToList();

        Assert.Contains("steps", Codes(Doc(steps: steps)));
    }

    [Fact]
    public void Step_defaults_come_from_the_action_type()
    {
        var automation = Create(Doc(steps: [Step("codigo", type: ActionType.Code, workspaceId: RepoId)]));

        var step = automation.Steps.Single();
        Assert.True(step.Permissions.WriteFiles);
        Assert.True(step.Permissions.PushCode);
        Assert.False(step.Permissions.DeleteFiles);
        Assert.Contains("git", step.Permissions.AllowedCommands);
        Assert.Equal(90, step.MaxDurationMinutes);
        Assert.Equal(["branch", "link_pr", "status_testes"], step.ReturnFields.Select(f => f.Name).ToArray());
        Assert.Null(step.MaxRetries);
    }

    [Fact]
    public void Explicit_values_override_the_action_type_defaults()
    {
        var document = Doc(steps: [new StepDocument("a", "A", "x", ActionType.Files,
            Permissions: PermissionSet.Blocked with { WriteFiles = true, DeleteFiles = true },
            MaxDurationMinutes: 5, MaxRetries: 0, ReturnFields: [new("total", ReturnFieldType.Number, 0, 100)])]);

        var step = Create(document).Steps.Single();

        Assert.True(step.Permissions.DeleteFiles);
        Assert.Equal(5, step.MaxDurationMinutes);
        Assert.Equal(0, step.MaxRetries);
        Assert.Equal(100, step.ReturnFields.Single().Max);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(2000, null)]
    [InlineData(null, 11)]
    [InlineData(null, -1)]
    public void Duration_and_retries_out_of_range_are_refused(int? minutes, int? retries)
    {
        var step = new StepDocument("a", "A", "x", ActionType.Free, MaxDurationMinutes: minutes, MaxRetries: retries);

        Assert.NotEmpty(Codes(Doc(steps: [step])));
    }

    [Fact]
    public void Context_file_outside_the_workspace_is_refused()
    {
        string[] Check(params string[] files) => Codes(Doc(steps: [new StepDocument("a", "A", "x", ActionType.Free, WorkspaceId: RepoId, ContextFiles: files)]));

        Assert.Empty(Check("docs/visao-do-produto.md", "/work/kerdos/README.md"));
        Assert.Contains("steps[0].contextFiles[0]", Check("../segredos.txt"));
        Assert.Contains("steps[0].contextFiles[0]", Check("/etc/passwd"));
        Assert.Contains("steps[0].contextFiles[0]", Check("/work/kerdos-outro/x.md"));
    }

    [Fact]
    public void Context_files_without_a_workspace_are_saved_and_the_activation_asks_for_the_workspace()
    {
        var document = Doc(steps: [new StepDocument("a", "Pesquisa", "x", ActionType.Free, ContextFiles: ["docs/a.md"])]);

        var automation = Create(document);

        Assert.Contains("steps[0].workspaceId", automation.GetActivationProblems(Activation()).Select(e => e.Code));
        Assert.Contains("steps[0].contextFiles", Codes(Doc(steps: [new StepDocument("a", "A", "x", ActionType.Free, ContextFiles: ["../fora.md"])])));
    }

    [Fact]
    public void Unrestricted_mode_needs_both_confirmations()
    {
        StepDocument Step(UnrestrictedConfirmation? confirmation)
            => new("a", "Aplicar tudo", "x", ActionType.Free, Unrestricted: true, UnrestrictedConfirmation: confirmation);

        Assert.Contains("steps[0].unrestrictedConfirmation", Codes(Doc(steps: [Step(null)])));
        Assert.Contains("steps[0].unrestrictedConfirmation", Codes(Doc(steps: [Step(new(true, ""))])));
        Assert.Contains("steps[0].unrestrictedConfirmation", Codes(Doc(steps: [Step(new(true, "aplicar tudo"))])));
        Assert.Contains("steps[0].unrestrictedConfirmation", Codes(Doc(steps: [Step(new(false, "Aplicar tudo"))])));
        Assert.Empty(Codes(Doc(steps: [Step(new(true, "Aplicar tudo"))])));
    }

    [Fact]
    public void Unrestricted_automation_is_flagged_and_keeps_the_mode_on_later_saves_without_reconfirming()
    {
        var automation = Create(Doc(steps: [new StepDocument("a", "Aplicar tudo", "x", ActionType.Free,
            Unrestricted: true, UnrestrictedConfirmation: new(true, "Aplicar tudo"))]));
        Assert.True(automation.HasUnrestrictedStep);

        var again = automation.Update(automation.ToDocument(), Rules());

        Assert.False(again.IsError);
        Assert.True(automation.HasUnrestrictedStep);
    }

    [Fact]
    public void Failed_confirmation_leaves_an_existing_step_restricted()
    {
        var automation = Create();
        var step = automation.ToDocument().Steps![0] with { Unrestricted = true };

        var result = automation.Update(automation.ToDocument() with { Steps = [step] }, Rules());

        Assert.True(result.IsError);
        Assert.False(automation.HasUnrestrictedStep);
    }

    [Fact]
    public void Entry_column_must_belong_to_the_destination_board()
    {
        SettingsDocument Settings(Guid column) => new(EntryColumns: [new EntryColumnDocument(TaskRunState.Succeeded, column)]);

        Assert.Empty(Codes(Doc(settings: Settings(ColumnId))));
        Assert.Contains("settings.entryColumns[0].columnId", Codes(Doc(settings: Settings(Guid.NewGuid()))));
        Assert.Contains("settings.entryColumns[0].columnId", Codes(Doc(settings: Settings(ColumnId), destination: false)));
    }

    [Fact]
    public void Entry_column_states_cannot_repeat()
        => Assert.Contains("settings.entryColumns[1].state", Codes(Doc(settings: new SettingsDocument(EntryColumns:
            [new(TaskRunState.Failed, ColumnId), new(TaskRunState.Failed, ColumnId)]))));

    [Fact]
    public void Settings_are_validated()
    {
        var codes = Codes(Doc(settings: new SettingsDocument(ApprovalDeadlineHours: 0, MaxRunsPerDay: 0, MaxCostPerMonth: 0)));

        Assert.Contains("settings.approvalDeadlineHours", codes);
        Assert.Contains("settings.maxRunsPerDay", codes);
        Assert.Contains("settings.maxCostPerMonth", codes);
    }

    [Fact]
    public void Every_problem_comes_back_at_once_with_its_path()
    {
        var codes = Codes(Doc("", steps:
        [
            new StepDocument("Ruim", "", "x", ActionType.Free, MaxRetries: 99),
            new StepDocument("b", "B", "x", (ActionType)99)
        ], triggers: [Every(1)]));

        Assert.True(codes.Length >= 5, string.Join(", ", codes));
        Assert.Contains("name", codes);
        Assert.Contains("steps[0].key", codes);
        Assert.Contains("steps[0].name", codes);
        Assert.Contains("steps[0].maxRetries", codes);
        Assert.Contains("steps[1].actionType", codes);
        Assert.Contains("triggers[0].schedule.everyMinutes", codes);
    }
}

public class AutomationTriggerTests
{
    private static string[] Codes(params TriggerDocument[] triggers)
    {
        var result = AutomationAggregate.Create(Doc(triggers: triggers), Rules());
        return result.IsError ? result.Errors.Select(e => e.Code).ToArray() : [];
    }

    private static TriggerDocument Of(Schedule schedule) => new(schedule);

    [Fact]
    public void Interval_below_the_configured_minimum_is_refused_citing_it()
    {
        var result = AutomationAggregate.Create(Doc(triggers: [Every(2)]), Rules(minInterval: 5));

        var error = Assert.Single(result.Errors);
        Assert.Equal("triggers[0].schedule.everyMinutes", error.Code);
        Assert.Contains("5 minutos", error.Description);
    }

    [Fact]
    public void Interval_at_the_minimum_is_accepted_and_the_minimum_follows_the_settings()
    {
        Assert.Empty(Codes(Every(5)));
        Assert.False(AutomationAggregate.Create(Doc(triggers: [Every(2)]), Rules(minInterval: 1)).IsError);
    }

    [Fact]
    public void Interval_window_needs_both_ends_in_hh_mm()
    {
        Assert.Contains("triggers[0].schedule.windowStart", Codes(Of(new Schedule(TriggerType.Interval, 30, WindowStart: "08:00"))));
        Assert.Contains("triggers[0].schedule.windowStart", Codes(Of(new Schedule(TriggerType.Interval, 30, WindowStart: "8h", WindowEnd: "20:00"))));
        Assert.Contains("triggers[0].schedule.windowStart", Codes(Of(new Schedule(TriggerType.Interval, 30, WindowStart: "08:00", WindowEnd: "08:00"))));
        Assert.Empty(Codes(Of(new Schedule(TriggerType.Interval, 120, WindowStart: "08:00", WindowEnd: "20:00",
            DaysOfWeek: [DayOfWeek.Monday, DayOfWeek.Tuesday]))));
    }

    [Fact]
    public void Fixed_times_need_valid_distinct_times_and_one_kind_of_day()
    {
        Assert.Empty(Codes(Of(new Schedule(TriggerType.FixedTimes, Times: ["13:00", "01:00"]))));
        Assert.Contains("triggers[0].schedule.times", Codes(Of(new Schedule(TriggerType.FixedTimes))));
        Assert.Contains("triggers[0].schedule.times", Codes(Of(new Schedule(TriggerType.FixedTimes, Times: ["25:00"]))));
        Assert.Contains("triggers[0].schedule.times", Codes(Of(new Schedule(TriggerType.FixedTimes, Times: ["01:00", "01:00"]))));
        Assert.Contains("triggers[0].schedule.daysOfMonth", Codes(Of(new Schedule(TriggerType.FixedTimes, Times: ["01:00"], DaysOfMonth: [32]))));
        Assert.Contains("triggers[0].schedule.daysOfMonth", Codes(Of(new Schedule(TriggerType.FixedTimes, Times: ["01:00"],
            DaysOfMonth: [1], DaysOfWeek: [DayOfWeek.Monday]))));
    }

    [Fact]
    public void One_time_trigger_must_be_in_the_future()
    {
        Assert.Contains("triggers[0].schedule.runAtUtc", Codes(Of(new Schedule(TriggerType.OneTime, RunAtUtc: Now.AddMinutes(-1)))));
        Assert.Contains("triggers[0].schedule.runAtUtc", Codes(Of(new Schedule(TriggerType.OneTime))));
        Assert.Empty(Codes(Of(new Schedule(TriggerType.OneTime, RunAtUtc: Now.AddDays(3)))));
    }

    [Fact]
    public void A_one_time_trigger_that_already_fired_does_not_block_editing_the_rest_of_the_automation()
    {
        var past = Now.AddMinutes(-1);
        var rules = Rules(now: Now.AddDays(-1));
        var automation = AutomationAggregate.Create(Doc(triggers: [Of(new Schedule(TriggerType.OneTime, RunAtUtc: past))]), rules).Value;

        var untouched = automation.Update(automation.ToDocument() with { Description = "outra coisa" }, Rules());
        var moved = automation.Update(automation.ToDocument() with
        {
            Triggers = [automation.ToDocument().Triggers![0] with { Schedule = new Schedule(TriggerType.OneTime, RunAtUtc: past.AddMinutes(1)) }]
        }, Rules());

        Assert.False(untouched.IsError);
        Assert.True(moved.IsError);
    }

    [Theory]
    [InlineData("99 * * * *", true)]
    [InlineData("*/5 * * * *", false)]
    [InlineData("", true)]
    public void Cron_expression_is_validated(string expression, bool refused)
        => Assert.Equal(refused, Codes(Of(new Schedule(TriggerType.Cron, CronExpression: expression))).Contains("triggers[0].schedule.cronExpression"));

    [Fact]
    public void Manual_trigger_needs_nothing()
        => Assert.Empty(Codes(Manual()));

    [Fact]
    public void Validity_window_run_cap_and_time_zone_are_checked()
    {
        Assert.Contains("triggers[0].endsAtUtc", Codes(new TriggerDocument(new Schedule(TriggerType.Manual), StartsAtUtc: Now, EndsAtUtc: Now)));
        Assert.Contains("triggers[0].maxRuns", Codes(new TriggerDocument(new Schedule(TriggerType.Manual), MaxRuns: 0)));
        Assert.Contains("triggers[0].timeZoneId", Codes(new TriggerDocument(new Schedule(TriggerType.Manual), TimeZoneId: "Marte/Olympus")));
        Assert.Empty(Codes(new TriggerDocument(new Schedule(TriggerType.Manual), StartsAtUtc: Now, EndsAtUtc: Now.AddDays(30), MaxRuns: 10, TimeZoneId: "America/Sao_Paulo")));
    }

    [Fact]
    public void Fields_foreign_to_the_trigger_type_are_dropped()
    {
        var automation = Create(Doc(triggers: [Of(new Schedule(TriggerType.Manual, EveryMinutes: 1, CronExpression: "x"))]));

        var schedule = automation.Triggers.Single().Schedule;
        Assert.Null(schedule.EveryMinutes);
        Assert.Null(schedule.CronExpression);
    }

    [Fact]
    public void Chained_trigger_needs_another_automation_and_no_cycle()
    {
        var sourceId = Guid.NewGuid();
        var chained = Of(new Schedule(TriggerType.Chained, SourceAutomationId: sourceId, ChainCondition: Condition.OnStatus(StatusConditionValue.Success)));
        var graph = new Dictionary<Guid, ChainNode> { [sourceId] = new("Pesquisa", []) };

        var result = AutomationAggregate.Create(Doc(triggers: [chained]), Rules(chain: graph));

        Assert.False(result.IsError);
        Assert.Contains("triggers[0].schedule.sourceAutomationId", Codes(Of(new Schedule(TriggerType.Chained))));
        Assert.Contains("triggers[0].schedule.chainCondition",
            Codes(Of(new Schedule(TriggerType.Chained, SourceAutomationId: sourceId, ChainCondition: Condition.Otherwise))));
    }

    [Fact]
    public void Indirect_chain_cycle_is_refused_citing_every_automation()
    {
        // A dispara B, B dispara C; ao salvar A como disparada por C, fecha o ciclo A → B → C → A.
        var a = Create(Doc("A"));
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        var graph = new Dictionary<Guid, ChainNode>
        {
            [a.Id] = new("A", []),
            [b] = new("B", [a.Id]),
            [c] = new("C", [b])
        };

        var result = a.Update(Doc("A", triggers: [Of(new Schedule(TriggerType.Chained, SourceAutomationId: c))]), Rules(chain: graph));

        var error = Assert.Single(result.Errors);
        Assert.Equal("triggers", error.Code);
        Assert.Contains("A → B → C → A", error.Description);
        Assert.Equal(TriggerType.Manual, Assert.Single(a.Triggers).Type);     // a recusa não altera a definição
    }

    [Fact]
    public void An_automation_cannot_chain_itself()
    {
        var a = Create(Doc("A"));

        var result = a.Update(Doc("A", triggers: [Of(new Schedule(TriggerType.Chained, SourceAutomationId: a.Id))]), Rules());

        Assert.Contains(result.Errors, e => e.Code == "triggers[0].schedule.sourceAutomationId");
    }
}

public class AutomationStateTests
{
    [Fact]
    public void Activation_makes_it_active_and_marks_it_as_ever_activated()
    {
        var automation = Create();

        var result = automation.Activate(Activation());

        Assert.False(result.IsError);
        Assert.Equal(AutomationStatus.Active, automation.Status);
        Assert.True(automation.EverActivated);
    }

    [Fact]
    public void Pause_keeps_configuration_and_history()
    {
        var automation = CreateActive();
        var before = automation.ToDocument();

        var paused = automation.Pause(Now.AddHours(1));

        Assert.False(paused.IsError);
        Assert.Equal(AutomationStatus.Paused, automation.Status);
        Assert.True(automation.EverActivated);
        Assert.Equal(AutomationSnapshots.Serialize(before), AutomationSnapshots.Serialize(automation.ToDocument()));
    }

    [Fact]
    public void Resume_reactivates_a_paused_automation_with_the_same_validation()
    {
        var automation = CreateActive();
        automation.Pause(Now);

        Assert.False(automation.Resume(Activation()).IsError);
        Assert.Equal(AutomationStatus.Active, automation.Status);
    }

    [Fact]
    public void A_suspended_automation_can_be_activated_again()
    {
        var automation = CreateActive();

        Assert.False(automation.Suspend(Now).IsError);
        Assert.Equal(AutomationStatus.Suspended, automation.Status);
        Assert.False(automation.Activate(Activation()).IsError);
        Assert.Equal(AutomationStatus.Active, automation.Status);
    }

    [Fact]
    public void Archive_blocks_edits_until_it_goes_back_to_draft()
    {
        var automation = CreateActive();

        Assert.False(automation.Archive(Now).IsError);
        Assert.Equal(AutomationStatus.Archived, automation.Status);
        Assert.Equal(AutomationErrors.Archived, automation.Update(Doc(), Rules()).FirstError);

        Assert.False(automation.Unarchive(Now).IsError);
        Assert.Equal(AutomationStatus.Draft, automation.Status);
        Assert.False(automation.Update(Doc(), Rules()).IsError);
    }

    [Fact]
    public void Invalid_transitions_are_conflicts_and_change_nothing()
    {
        var draft = Create();
        var active = CreateActive();
        var archived = CreateActive();
        archived.Archive(Now);

        Assert.Equal(AutomationErrors.InvalidTransition, draft.Pause(Now).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, draft.Suspend(Now).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, draft.Unarchive(Now).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, draft.Resume(Activation()).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, active.Activate(Activation()).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, active.Unarchive(Now).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, archived.Pause(Now).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, archived.Archive(Now).FirstError);
        Assert.Equal(AutomationErrors.InvalidTransition, archived.Activate(Activation()).FirstError);
        Assert.Equal(AutomationStatus.Draft, draft.Status);
        Assert.Equal(AutomationStatus.Active, active.Status);
    }

    [Fact]
    public void Failed_activation_leaves_the_state_alone()
    {
        var automation = Create(Doc(destination: false));

        var result = automation.Activate(Activation());

        Assert.True(result.IsError);
        Assert.Equal(AutomationStatus.Draft, automation.Status);
        Assert.False(automation.EverActivated);
    }

    [Fact]
    public void Marking_deleted_hides_it_and_blocks_transitions()
    {
        var automation = Create();

        automation.MarkDeleted(Now);

        Assert.True(automation.IsDeleted);
        Assert.Equal(AutomationErrors.InvalidTransition, automation.Activate(Activation()).FirstError);
        Assert.Equal(AutomationErrors.Archived, automation.Update(Doc(), Rules()).FirstError);
    }
}

public class AutomationActivationTests
{
    private static string[] Problems(AutomationDocument document, ActivationContext? context = null)
        => Create(document).GetActivationProblems(context ?? Activation()).Select(e => e.Code).ToArray();

    [Fact]
    public void A_complete_automation_has_no_problems()
        => Assert.Empty(Problems(Doc()));

    [Fact]
    public void Claude_unavailable_blocks_activation_with_its_message()
    {
        var automation = Create();

        var result = automation.Activate(Activation(claudeReady: false));

        Assert.Contains(result.Errors, e => e.Code == "claude" && e.Description.Contains("não instalado"));
    }

    [Fact]
    public void Commands_without_the_system_shell_block_activation_but_other_steps_do_not()
    {
        var withCommands = Create(Doc(steps: [Step("compilar") with { Permissions = new PermissionSet(false, false, false, [], ["git branch"], [], false) }]));
        var noShell = Activation() with { ShellReady = false, ShellMessage = "Falta o Git for Windows." };

        Assert.Contains(withCommands.GetActivationProblems(noShell), e => e.Code == "shell" && e.Description.Contains("Git for Windows"));
        Assert.DoesNotContain(withCommands.GetActivationProblems(Activation()), e => e.Code == "shell");
        Assert.DoesNotContain(Create().GetActivationProblems(noShell), e => e.Code == "shell");
    }

    [Fact]
    public void Step_without_instruction_is_cited_by_name()
    {
        var automation = Create(Doc(steps: [Step("pesquisa", "Pesquisa", instruction: "  ")]));

        var error = Assert.Single(automation.GetActivationProblems(Activation()));

        Assert.Equal("steps[0].instruction", error.Code);
        Assert.Contains("Pesquisa", error.Description);
    }

    [Fact]
    public void Workspace_removed_or_unavailable_is_refused_citing_the_step()
    {
        var gone = Guid.NewGuid();
        var automation = Create(Doc(steps: [new StepDocument("pesquisa", "Pesquisa", "x", ActionType.Free, WorkspaceId: gone)]));

        var problem = Assert.Single(automation.GetActivationProblems(Activation()));

        Assert.Equal("steps[0].workspaceId", problem.Code);
        Assert.Contains("espaço de trabalho indisponível", problem.Description);
        Assert.Contains("Pesquisa", problem.Description);

        var unavailable = Rules() with
        {
            Workspaces = new Dictionary<Guid, WorkspaceInfo> { [gone] = new("Antigo", "/x", ExtendFile.Noctua.Domain.Modules.Workspace.Enums.WorkspaceKind.Folder, false) }
        };
        Assert.Contains("espaço de trabalho indisponível",
            Assert.Single(automation.GetActivationProblems(Activation(unavailable))).Description);
    }

    [Fact]
    public void Code_step_on_a_plain_folder_or_without_workspace_is_refused()
    {
        Assert.Contains("steps[0].workspaceId", Problems(Doc(steps: [Step("codigo", type: ActionType.Code, workspaceId: FolderId)])));
        Assert.Contains("steps[0].workspaceId", Problems(Doc(steps: [Step("codigo", type: ActionType.Code)])));
        Assert.Empty(Problems(Doc(steps: [Step("codigo", type: ActionType.Code, workspaceId: RepoId)])));
    }

    [Fact]
    public void Destination_missing_or_removed_is_refused()
    {
        Assert.Contains("destination", Problems(Doc(destination: false)));

        var gone = Rules() with { Destinations = new Dictionary<Guid, DestinationInfo>() };
        Assert.Contains("destination", Problems(Doc(), Activation(gone)));
    }

    [Fact]
    public void Entry_column_that_no_longer_exists_is_refused()
    {
        var document = Doc(settings: new SettingsDocument(EntryColumns: [new EntryColumnDocument(TaskRunState.Failed, ColumnId)]));
        var automation = Create(document);
        var withoutColumn = Rules() with
        {
            Destinations = new Dictionary<Guid, DestinationInfo> { [BoardId] = new(DestinationKind.Board, "Kerdos", new HashSet<Guid>()) }
        };

        Assert.Contains("settings.entryColumns", automation.GetActivationProblems(Activation(withoutColumn)).Select(e => e.Code));
    }

    [Fact]
    public void Undefined_variable_is_allowed_in_a_draft_but_refused_on_activation_citing_it()
    {
        var automation = Create(Doc(steps: [Step("pesquisa", instruction: "Pesquise {produto} em {app}.")], variables: [new("app", "Kerdos")]));

        var problem = Assert.Single(automation.GetActivationProblems(Activation()));

        Assert.Equal("steps[0].instruction", problem.Code);
        Assert.Contains("{produto}", problem.Description);
    }

    [Fact]
    public void Secret_that_does_not_exist_is_refused()
    {
        var document = Doc(steps: [Step("planilha", instruction: "Use {segredos.SHEETS_TOKEN}.")]);

        Assert.Contains("steps[0].instruction", Problems(document));
        Assert.Empty(Problems(document, Activation(secrets: ["SHEETS_TOKEN"])));
    }

    [Fact]
    public void Step_references_must_name_an_earlier_step_and_a_field_it_returns()
    {
        var fields = new[] { new ReturnField("features", ReturnFieldType.TextList) };

        Assert.Empty(Problems(Doc(steps:
        [
            Step("pesquisa", fields: fields, links: [Link("plano")]),
            Step("plano", instruction: "Resumo: {etapas.pesquisa.resumo}; itens: {etapas.pesquisa.features}")
        ])));
        Assert.Contains("steps[1].instruction", Problems(Doc(steps:
        [
            Step("pesquisa", links: [Link("plano")]),
            Step("plano", instruction: "{etapas.fantasma.resumo}")
        ])));
        Assert.Contains("steps[1].instruction", Problems(Doc(steps:
        [
            Step("pesquisa", links: [Link("plano")]),
            Step("plano", instruction: "{etapas.pesquisa.inexistente}")
        ])));
        Assert.Contains("steps[0].instruction", Problems(Doc(steps:
        [
            Step("pesquisa", instruction: "{etapas.plano.resumo}", links: [Link("plano")]),
            Step("plano")
        ])));
    }

    [Fact]
    public void Model_profile_that_is_gone_or_whose_last_test_failed_is_refused()
    {
        var withProfile = Doc() with { ModelProfileId = ProfileId };
        var gone = Doc() with { ModelProfileId = Guid.NewGuid() };

        Assert.Empty(Problems(withProfile));
        Assert.Contains("modelProfileId", Problems(gone));
        Assert.Contains("modelProfileId", Problems(withProfile, Activation(failedModels: ["opus"])));
        Assert.Contains("steps[0].modelProfileId",
            Problems(Doc(steps: [new StepDocument("a", "A", "x", ActionType.Free, ModelProfileId: ProfileId)]), Activation(failedModels: ["opus"])));
    }

    [Fact]
    public void Missing_trigger_and_expired_or_past_triggers_are_refused()
    {
        Assert.Contains("triggers", Problems(Doc(triggers: [])));

        var expired = Create(Doc(triggers: [new TriggerDocument(new Schedule(TriggerType.Manual), EndsAtUtc: Now.AddDays(1))]));
        var later = Activation(Rules(now: Now.AddDays(2)));
        Assert.Contains("triggers[0].endsAtUtc", expired.GetActivationProblems(later).Select(e => e.Code));

        var oneTime = Create(Doc(triggers: [new TriggerDocument(new Schedule(TriggerType.OneTime, RunAtUtc: Now.AddHours(1)))]));
        Assert.Contains("triggers[0].schedule.runAtUtc", oneTime.GetActivationProblems(later).Select(e => e.Code));
    }

    [Fact]
    public void Interval_below_a_raised_minimum_is_refused_on_activation()
    {
        var automation = Create(Doc(triggers: [Every(5)]));

        Assert.Contains("triggers[0].schedule.everyMinutes", automation.GetActivationProblems(Activation(Rules(minInterval: 15))).Select(e => e.Code));
    }

    [Fact]
    public void Chained_source_that_is_gone_is_refused()
    {
        var source = Guid.NewGuid();
        var graph = new Dictionary<Guid, ChainNode> { [source] = new("Pesquisa", []) };
        var automation = AutomationAggregate.Create(
            Doc(triggers: [new TriggerDocument(new Schedule(TriggerType.Chained, SourceAutomationId: source))]), Rules(chain: graph)).Value;

        Assert.Empty(automation.GetActivationProblems(Activation(Rules(chain: graph))));
        Assert.Contains("triggers[0].schedule.sourceAutomationId", automation.GetActivationProblems(Activation()).Select(e => e.Code));
    }

    [Fact]
    public void Every_reason_is_listed_at_once()
    {
        var automation = Create(Doc(
            steps: [new StepDocument("a", "A", " ", ActionType.Code, WorkspaceId: Guid.NewGuid())], triggers: [], destination: false));

        var result = automation.Activate(Activation(claudeReady: false));

        var codes = result.Errors.Select(e => e.Code).ToArray();
        Assert.Contains("claude", codes);
        Assert.Contains("destination", codes);
        Assert.Contains("triggers", codes);
        Assert.Contains("steps[0].instruction", codes);
        Assert.Contains("steps[0].workspaceId", codes);
    }
}

public class AutomationVersioningTests
{
    [Fact]
    public void Recording_versions_numbers_them_in_sequence_with_the_snapshot()
    {
        var automation = CreateActive();

        var first = automation.RecordVersion(AutomationSnapshots.Serialize(automation.ToDocument()), Now);
        var second = automation.RecordVersion("{}", Now.AddHours(1));

        Assert.Equal(1, first.Number);
        Assert.Equal(2, second.Number);
        Assert.Equal(2, automation.CurrentVersion);
        Assert.Equal(automation.Id, first.AutomationId);
        Assert.Equal(Now.AddHours(1), second.CreatedAtUtc);
    }

    [Fact]
    public void A_draft_never_activated_has_no_versions()
    {
        var automation = Create();
        automation.Update(Doc("Outro nome"), Rules());

        Assert.False(automation.EverActivated);
        Assert.Equal(0, automation.CurrentVersion);
    }

    [Fact]
    public void Snapshot_round_trips_the_whole_definition_with_stable_identities()
    {
        var document = Doc(steps:
        [
            Step("pesquisa", fields: [new ReturnField("relevancia", ReturnFieldType.Number, 0, 10)],
                links: [Link("plano", Condition.OnField("relevancia", ConditionOperator.GreaterThanOrEqual, "7")), Link("fim", Condition.Otherwise)]),
            Step("plano", links: [Link("fim")]),
            Step("fim")
        ], triggers: [Every(30), new TriggerDocument(new Schedule(TriggerType.Cron, CronExpression: "0 7 * * 1"), TimeZoneId: "America/Sao_Paulo")],
            variables: [new("app", "Kerdos", "Nome do app")]) with { Tags = ["kerdos"], Description = "d" };
        var automation = Create(document);

        var json = AutomationSnapshots.Serialize(automation.ToDocument());
        var restored = AutomationSnapshots.Deserialize(json).Value;

        Assert.Contains("\"snapshotSchema\":1", json);
        Assert.Equal(AutomationSnapshots.Serialize(automation.ToDocument()), AutomationSnapshots.Serialize(restored));
        Assert.Equal(automation.Steps.Select(s => s.Id), restored.Steps!.Select(s => s.Id!.Value));
        Assert.Equal(automation.Triggers.Select(t => t.Id), restored.Triggers!.Select(t => t.Id!.Value));
    }

    [Fact]
    public void Saving_the_same_document_again_changes_nothing_in_the_snapshot()
    {
        var automation = Create(Doc(steps: [Step("a", links: [Link("b")]), Step("b")], triggers: [Every(30), Manual()]));
        var before = AutomationSnapshots.Serialize(automation.ToDocument());

        automation.Update(automation.ToDocument(), Rules());

        Assert.Equal(before, AutomationSnapshots.Serialize(automation.ToDocument()));
    }

    [Fact]
    public void Snapshot_with_an_unknown_schema_or_garbage_is_refused()
    {
        Assert.True(AutomationSnapshots.Deserialize("{\"snapshotSchema\":2,\"automation\":{\"name\":\"x\"}}").IsError);
        Assert.True(AutomationSnapshots.Deserialize("não é json").IsError);
        Assert.True(AutomationSnapshots.Deserialize("{}").IsError);
    }

    [Fact]
    public void The_unrestricted_confirmation_never_goes_into_a_snapshot()
    {
        var step = new StepDocument("a", "Aplicar", "x", ActionType.Free, Unrestricted: true, UnrestrictedConfirmation: new(true, "Aplicar"));

        var json = AutomationSnapshots.Serialize(Doc(steps: [step]));

        Assert.DoesNotContain("unrestrictedConfirmation", json);
    }

    [Fact]
    public void Restoring_a_snapshot_reuses_the_step_and_trigger_identities()
    {
        var automation = Create(Doc(steps: [Step("a", links: [Link("b")]), Step("b")], triggers: [Every(30)]));
        var snapshot = AutomationSnapshots.Deserialize(AutomationSnapshots.Serialize(automation.ToDocument())).Value;
        var ids = automation.Steps.Select(s => s.Id).ToArray();

        automation.Update(Doc(steps: [Step("novo")]), Rules());
        var restored = automation.Update(snapshot, Rules());

        Assert.False(restored.IsError);
        Assert.Equal(ids, automation.Steps.OrderBy(s => s.Position).Select(s => s.Id));
    }

    [Fact]
    public void Renaming_a_step_key_keeps_its_identity_and_rewrites_references()
    {
        var automation = Create(Doc(steps:
        [
            Step("pesquisa", fields: [new ReturnField("features", ReturnFieldType.TextList)], links: [Link("plano")]),
            Step("plano", instruction: "Resumo {etapas.pesquisa.resumo}", repeat: new RepeatSettings("pesquisa", "features"))
        ]));
        var researchId = automation.Steps.First().Id;

        var renamed = automation.RenameStepKey(researchId, "busca", Now.AddHours(1));

        Assert.False(renamed.IsError);
        Assert.Equal("busca", automation.Steps.First(s => s.Id == researchId).Key);
        var plan = automation.Steps.Single(s => s.Key == "plano");
        Assert.Equal("Resumo {etapas.busca.resumo}", plan.Instruction);
        Assert.Equal("busca", plan.Repeat!.SourceStepKey);
        Assert.Empty(automation.GetActivationProblems(Activation()));
    }

    [Fact]
    public void Renaming_through_the_document_follows_the_identity_and_updates_the_other_instructions()
    {
        var automation = Create(Doc(steps:
        [
            Step("pesquisa", links: [Link("plano")]),
            Step("plano", instruction: "{etapas.pesquisa.resumo}")
        ]));
        var document = automation.ToDocument();
        var edited = document with
        {
            Steps = [document.Steps![0] with { Key = "busca" }, document.Steps[1] with { Links = null }]
        };
        edited = edited with { Steps = [edited.Steps![0] with { Links = [Link("plano")] }, edited.Steps[1]] };

        var result = automation.Update(edited, Rules());

        Assert.False(result.IsError, result.IsError ? string.Join("; ", result.Errors.Select(e => e.Description)) : "");
        Assert.Equal(document.Steps[0].Id, automation.Steps.First(s => s.Key == "busca").Id);
        Assert.Equal("{etapas.busca.resumo}", automation.Steps.Single(s => s.Key == "plano").Instruction);
    }

    [Fact]
    public void Renaming_to_a_taken_or_invalid_key_is_refused()
    {
        var automation = Create(Doc(steps: [Step("a", links: [Link("b")]), Step("b")]));
        var id = automation.Steps.First().Id;

        Assert.True(automation.RenameStepKey(id, "b", Now).IsError);
        Assert.True(automation.RenameStepKey(id, "Ruim", Now).IsError);
        Assert.True(automation.RenameStepKey(Guid.NewGuid(), "x", Now).IsError);
        Assert.Equal("a", automation.Steps.First().Key);
    }
}

public class AutomationDiffTests
{
    // Uma só definição: cada criação gera identidades novas, e a comparação é pela identidade.
    private static readonly AutomationDocument Shared = Create(Doc(steps:
    [
        Step("pesquisa", instruction: "Pesquise.", links: [Link("plano")]),
        Step("plano", instruction: "Planeje.")
    ], triggers: [Every(30)])).ToDocument();

    private static AutomationDocument Base() => Shared;

    [Fact]
    public void Identical_documents_have_no_differences()
        => Assert.Empty(AutomationDiff.Compute(Base(), Base()));

    [Fact]
    public void Added_changed_and_removed_steps_are_told_apart_by_identity()
    {
        var older = Base();
        var newer = older with
        {
            Steps =
            [
                older.Steps![0] with { Instruction = "Pesquise melhor.", Links = [new LinkDocument("resumo")] },
                new StepDocument("resumo", "Resumo", "x", ActionType.Free, Id: Guid.NewGuid())
            ]
        };

        var diff = AutomationDiff.Compute(older, newer);

        var changed = Assert.Single(diff, d => d.Scope == DiffScope.Step && d.Kind == DiffKind.Changed);
        Assert.Equal(older.Steps[0].Id, changed.Id);
        var field = Assert.Single(changed.Fields);
        Assert.Equal("instruction", field.Field);
        Assert.Contains("Pesquise.", field.Before);
        Assert.Contains("Pesquise melhor.", field.After);
        Assert.Single(diff, d => d.Scope == DiffScope.Step && d.Kind == DiffKind.Added && d.Subject == "Resumo");
        Assert.Single(diff, d => d.Scope == DiffScope.Step && d.Kind == DiffKind.Removed && d.Subject == "PLANO");
        Assert.Single(diff, d => d.Scope == DiffScope.Link && d.Kind == DiffKind.Removed);
        Assert.Single(diff, d => d.Scope == DiffScope.Link && d.Kind == DiffKind.Added);
    }

    [Fact]
    public void Renaming_a_step_is_a_change_not_a_removal_and_an_addition()
    {
        var older = Base();
        var newer = older with { Steps = [older.Steps![0] with { Name = "Busca" }, older.Steps[1]] };

        var diff = AutomationDiff.Compute(older, newer);

        var entry = Assert.Single(diff, d => d.Scope == DiffScope.Step);
        Assert.Equal(DiffKind.Changed, entry.Kind);
        Assert.Equal("name", Assert.Single(entry.Fields).Field);
    }

    [Fact]
    public void Link_condition_changes_and_trigger_changes_are_reported()
    {
        var older = Base();
        var newer = older with
        {
            Steps = [older.Steps![0] with { Links = [new LinkDocument("plano", Condition.OnStatus(StatusConditionValue.Success))] }, older.Steps[1]],
            Triggers = [older.Triggers![0] with { Schedule = older.Triggers[0].Schedule with { EveryMinutes = 60 } }, new TriggerDocument(new Schedule(TriggerType.Manual), Id: Guid.NewGuid())]
        };

        var diff = AutomationDiff.Compute(older, newer);

        Assert.Equal("condition", Assert.Single(Assert.Single(diff, d => d.Scope == DiffScope.Link).Fields).Field);
        Assert.Single(diff, d => d.Scope == DiffScope.Trigger && d.Kind == DiffKind.Changed);
        Assert.Single(diff, d => d.Scope == DiffScope.Trigger && d.Kind == DiffKind.Added);
    }

    [Fact]
    public void Automation_level_fields_are_compared_one_by_one()
    {
        var older = Base();
        var newer = older with { Name = "Outro", Description = "d", Tags = ["x"] };

        var entry = Assert.Single(AutomationDiff.Compute(older, newer));

        Assert.Equal(DiffScope.Automation, entry.Scope);
        Assert.Equal(["description", "name", "tags"], entry.Fields.Select(f => f.Field).ToArray());
    }

    [Fact]
    public void Diff_is_computed_between_snapshots_read_back_from_json()
    {
        var older = AutomationSnapshots.Deserialize(AutomationSnapshots.Serialize(Base())).Value;
        var newer = AutomationSnapshots.Deserialize(AutomationSnapshots.Serialize(Base() with { Description = "novo" })).Value;

        Assert.Equal("description", Assert.Single(Assert.Single(AutomationDiff.Compute(older, newer)).Fields).Field);
    }
}
