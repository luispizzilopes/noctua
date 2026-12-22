using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Reexecutar a partir de qualquer etapa do caminho percorrido, reaproveitando as saídas anteriores (RN-E12 a RN-E14).</summary>
public class RunResumeTests
{
    private static readonly DateTime T = ExtendFile.Noctua.Tests.Support.FakeClock.DefaultNow;

    private static readonly AutomationDocument Linear = Doc(steps:
    [
        Step("pesquisa", links: [Link("plano")]),
        Step("plano", links: [Link("pr")]),
        Step("pr")
    ]);

    /// <summary>Execução que percorreu as etapas, uma depois da outra, e terminou em <paramref name="final"/>.</summary>
    private static Run Finished(RunState final, params (string Key, StepRunState State, int? Item)[] passes)
    {
        var run = Run.Create(Guid.NewGuid(), "Novas features", 3, null, TriggerKind.Manual, false, AutomationPriority.Normal, T,
            new Dictionary<string, string> { ["tema"] = "financas" }, passes.FirstOrDefault().Key ?? "pesquisa", null, T);
        run.Queue(T);
        run.Start(T);

        var minute = 0;
        foreach (var (key, state, item) in passes)
        {
            var stepRun = run.BeginStep(Guid.NewGuid(), key, item, T.AddMinutes(++minute)).Value;
            var failure = state == StepRunState.Failed ? new StepFailure(FailureKind.Configuration, "falhou") : null;
            var details = new StepRunDetails(EffectiveModel: "opus", Usage: new StepUsage(1000, 500, 100, 0, 0, 0.5m));
            run.CompleteStep(stepRun.Id, state, state == StepRunState.Failed ? null : new StepOutput($"saída de {key}"), failure, T.AddMinutes(minute), details);
        }

        Assert.False(run.Finish(final, null, T.AddHours(1)).IsError);
        return run;
    }

    private static Run Complete() => Finished(RunState.Completed,
        ("pesquisa", StepRunState.Succeeded, null), ("plano", StepRunState.Succeeded, null), ("pr", StepRunState.Succeeded, null));

    private static Run Resume(Run original, AutomationDocument definition, string from, string? instruction = null, Dictionary<string, string>? variables = null)
        => Run.CreateResumed(original, definition, from, instruction, variables, AutomationPriority.Normal, T.AddDays(1), T.AddDays(1)).Value;

    // ---------- 1.1 origem e marca de reaproveitamento

    [Fact]
    public void Resume_origins_with_the_same_values_are_equal_even_with_different_dictionary_instances()
    {
        var id = Guid.NewGuid();
        var a = new ResumeOrigin(id, "plano", "foque em acessibilidade", new Dictionary<string, string> { ["tema"] = "saude" });
        var b = new ResumeOrigin(id, "plano", "foque em acessibilidade", new Dictionary<string, string> { ["tema"] = "saude" });

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { VariableOverrides = new Dictionary<string, string> { ["tema"] = "outro" } });
        Assert.NotEqual(a, b with { InstructionOverride = null });
    }

    [Fact]
    public void Resume_origin_survives_a_json_round_trip()
    {
        var origin = new ResumeOrigin(Guid.NewGuid(), "plano", "mais curto", new Dictionary<string, string> { ["tema"] = "saude" });

        var back = JsonSerializer.Deserialize<ResumeOrigin>(JsonSerializer.Serialize(origin));

        Assert.Equal(origin, back);
    }

    [Fact]
    public void Reused_steps_are_copies_marked_with_the_source_run_and_carry_no_usage()
    {
        var original = Complete();
        var source = original.StepRuns.Single(s => s.StepKey == "pesquisa");

        var resumed = Resume(original, Linear, "plano");

        var copy = Assert.Single(resumed.StepRuns);
        Assert.Equal(StepRunState.Reused, copy.State);
        Assert.Equal(original.Id, copy.ReusedFromRunId);
        Assert.NotEqual(source.Id, copy.Id);
        Assert.Equal("saída de pesquisa", copy.Output!.Summary);
        Assert.Null(copy.Details!.Usage);
        Assert.Equal("opus", copy.Details.EffectiveModel);
        // A original não muda: nem a marca, nem o consumo.
        Assert.Null(source.ReusedFromRunId);
        Assert.NotNull(source.Details!.Usage);
        Assert.Equal(StepRunState.Succeeded, source.State);
    }

    [Fact]
    public void The_reused_output_is_the_one_the_following_steps_saw_including_the_approval_edit()
    {
        var run = Run.Create(Guid.NewGuid(), "Novas features", 3, null, TriggerKind.Manual, false, AutomationPriority.Normal, T, null, "pesquisa", null, T);
        run.Queue(T);
        run.Start(T);
        var step = run.BeginStep(Guid.NewGuid(), "pesquisa", null, T.AddMinutes(1)).Value;
        run.CompleteStep(step.Id, StepRunState.Succeeded, new StepOutput("original"), null, T.AddMinutes(1));
        run.SetNextStep("plano", null);
        run.RequestApproval(step.Id, "plano", T.AddHours(24), T);
        run.Approve(new StepOutput("editada"), T.AddMinutes(2));
        run.Start(T.AddMinutes(3));
        var plan = run.BeginStep(Guid.NewGuid(), "plano", null, T.AddMinutes(4)).Value;
        run.CompleteStep(plan.Id, StepRunState.Succeeded, new StepOutput("plano ok"), null, T.AddMinutes(4));
        run.Finish(RunState.Completed, null, T.AddHours(1));

        var resumed = Resume(run, Linear, "plano");

        Assert.Equal("editada", Assert.Single(resumed.StepRuns).Output!.Summary);
    }

    // ---------- 1.2 caminho percorrido e ponto de partida

    [Fact]
    public void Resuming_from_a_middle_step_reuses_only_what_came_before_it()
    {
        var original = Complete();

        var resumed = Resume(original, Linear, "plano", instruction: "foque em acessibilidade", variables: new() { ["tema"] = "saude", ["nivel"] = "2" });

        Assert.Equal(RunState.Scheduled, resumed.State);
        Assert.Equal("plano", resumed.NextStepKey);
        Assert.Equal("plano", resumed.StartFromStepKey);
        Assert.Equal(original.Id, resumed.RerunOfId);
        Assert.Equal(TriggerKind.Rerun, resumed.Trigger);
        Assert.Equal(original.AutomationVersion, resumed.AutomationVersion);
        Assert.Equal(["pesquisa"], resumed.StepRuns.Select(s => s.StepKey));
        Assert.Equal(new ResumeOrigin(original.Id, "plano", "foque em acessibilidade", new Dictionary<string, string> { ["tema"] = "saude", ["nivel"] = "2" }), resumed.ResumeOrigin);
        // Os valores novos valem sobre os da original; os que não mudaram ficam.
        Assert.Equal("saude", resumed.Variables["tema"]);
        Assert.Equal("2", resumed.Variables["nivel"]);
        Assert.Equal("financas", original.Variables["tema"]);
    }

    [Fact]
    public void Resuming_from_the_first_step_reuses_nothing()
    {
        var resumed = Resume(Complete(), Linear, "pesquisa");

        Assert.Empty(resumed.StepRuns);
        Assert.Equal("pesquisa", resumed.NextStepKey);
    }

    [Theory]
    [InlineData(RunState.Completed)]
    [InlineData(RunState.CompletedWithFailures)]
    public void Resuming_works_from_any_final_state_that_walked_the_path(RunState final)
    {
        var original = Finished(final, ("pesquisa", StepRunState.Succeeded, null), ("plano", StepRunState.Succeeded, null));

        Assert.False(Run.CreateResumed(original, Linear, "plano", null, null, AutomationPriority.Normal, T, T).IsError);
    }

    [Fact]
    public void Resuming_a_cancelled_run_from_the_step_that_was_open()
    {
        var run = Run.Create(Guid.NewGuid(), "Novas features", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, T, null, "pesquisa", null, T);
        run.Queue(T);
        run.Start(T);
        var done = run.BeginStep(Guid.NewGuid(), "pesquisa", null, T.AddMinutes(1)).Value;
        run.CompleteStep(done.Id, StepRunState.Succeeded, new StepOutput("ok"), null, T.AddMinutes(1));
        run.BeginStep(Guid.NewGuid(), "plano", null, T.AddMinutes(2));
        run.Cancel("cancelada", T.AddMinutes(3));

        var resumed = Resume(run, Linear, "plano");

        Assert.Equal(["pesquisa"], resumed.StepRuns.Select(s => s.StepKey));
    }

    [Fact]
    public void A_step_the_run_never_reached_is_refused()
    {
        var original = Finished(RunState.CompletedWithoutAction, ("pesquisa", StepRunState.NothingFound, null));

        var plano = Run.CreateResumed(original, Linear, "plano", null, null, AutomationPriority.Normal, T, T);

        Assert.True(plano.IsError);
        Assert.Equal("fromStepKey", plano.FirstError.Code);
        Assert.False(Run.CreateResumed(original, Linear, "pesquisa", null, null, AutomationPriority.Normal, T, T).IsError);
    }

    [Fact]
    public void With_branches_only_the_path_that_ran_is_available()
    {
        var branched = Doc(steps:
        [
            Step("pesquisa", links: [Link("plano"), Link("ideia")]),
            Step("plano"), Step("ideia")
        ]);
        var original = Finished(RunState.Completed, ("pesquisa", StepRunState.Succeeded, null), ("ideia", StepRunState.Succeeded, null));

        Assert.Equal(["pesquisa", "ideia"], RunResume.TraveledPath(original));
        Assert.False(Run.CreateResumed(original, branched, "ideia", null, null, AutomationPriority.Normal, T, T).IsError);
        Assert.True(Run.CreateResumed(original, branched, "plano", null, null, AutomationPriority.Normal, T, T).IsError);
    }

    [Fact]
    public void A_run_that_has_not_finished_cannot_be_resumed()
    {
        var running = Run.Create(Guid.NewGuid(), "Novas features", 1, null, TriggerKind.Manual, false, AutomationPriority.Normal, T, null, "pesquisa", null, T);
        running.Queue(T);

        var result = Run.CreateResumed(running, Linear, "pesquisa", null, null, AutomationPriority.Normal, T, T);

        Assert.Equal("Run.NotFinal", result.FirstError.Code);
    }

    [Fact]
    public void A_failed_step_with_no_output_is_not_reused_but_can_be_the_starting_point()
    {
        var original = Finished(RunState.Failed, ("pesquisa", StepRunState.Succeeded, null), ("plano", StepRunState.Failed, null));

        var resumed = Resume(original, Linear, "plano");

        Assert.Equal(["pesquisa"], resumed.StepRuns.Select(s => s.StepKey));
    }

    // ---------- bloco de repetição

    private static readonly AutomationDocument Repeating = Doc(steps:
    [
        Step("pesquisa", links: [Link("implementar")]),
        Step("implementar", repeat: new RepeatSettings("pesquisa", "features", EndStepKey: "pr"), links: [Link("pr")]),
        Step("pr", links: [Link("fim")]),
        Step("fim")
    ]);

    private static Run RepeatingRun() => Finished(RunState.Completed,
        ("pesquisa", StepRunState.Succeeded, null),
        ("implementar", StepRunState.Succeeded, 0), ("pr", StepRunState.Succeeded, 0),
        ("implementar", StepRunState.Succeeded, 1), ("pr", StepRunState.Succeeded, 1),
        ("fim", StepRunState.Succeeded, null));

    [Fact]
    public void A_step_inside_a_repeat_block_resumes_at_the_start_of_the_block()
    {
        var original = RepeatingRun();
        original.BeginRepeat("implementar", ["a", "b"], 10);

        var resumed = Resume(original, Repeating, "pr");

        Assert.Equal("implementar", resumed.NextStepKey);
        Assert.Equal("implementar", resumed.StartFromStepKey);
        Assert.Equal("pr", resumed.ResumeOrigin!.FromStepKey);
        Assert.Equal(["pesquisa"], resumed.StepRuns.Select(s => s.StepKey));
        Assert.Empty(resumed.ItemRuns);
    }

    [Fact]
    public void A_step_after_a_finished_block_reuses_every_pass_and_the_item_list()
    {
        var original = RepeatingRun();
        original.BeginRepeat("implementar", ["a", "b"], 10);
        original.CompleteCurrentItem("a feito", null);
        original.AdvanceItem();
        original.CompleteCurrentItem("b feito", null);

        var resumed = Resume(original, Repeating, "fim");

        Assert.Equal(5, resumed.StepRuns.Count);
        Assert.All(resumed.StepRuns, s => Assert.Equal(StepRunState.Reused, s.State));
        Assert.Equal(["a", "b"], resumed.ItemRuns.OrderBy(i => i.Index).Select(i => i.Value));
        Assert.Equal(["a feito", "b feito"], resumed.ItemRuns.OrderBy(i => i.Index).Select(i => i.Summary));
        // O resultado de cada item continua visível para a etapa seguinte.
        Assert.True(RunOutputs.Latest(resumed).ContainsKey("implementar"));
    }

    // ---------- ajuste só para a etapa escolhida

    [Fact]
    public void The_instruction_override_is_only_for_the_chosen_step()
    {
        var resumed = Resume(Complete(), Linear, "plano", instruction: "  foque em acessibilidade  ");

        Assert.Equal("foque em acessibilidade", resumed.InstructionOverrideFor("plano"));
        Assert.Null(resumed.InstructionOverrideFor("pr"));
        Assert.Null(resumed.InstructionOverrideFor("pesquisa"));
        Assert.Null(Resume(Complete(), Linear, "plano", instruction: "   ").InstructionOverrideFor("plano"));
    }

    // ---------- 1.3 branch de refação

    [Fact]
    public void Branch_names_only_get_the_redo_suffix_from_the_second_time_on()
    {
        var local = new DateTime(2026, 12, 22, 9, 30, 0);

        Assert.Equal("noctua/novas-features/2026-12-22-0930", BranchNames.Build("Novas Features", local, null, null));
        Assert.Equal("noctua/novas-features/2026-12-22-0930", BranchNames.Build("Novas Features", local, null, null, redoIndex: 1));
        Assert.Equal("noctua/novas-features/2026-12-22-0930-r2", BranchNames.Build("Novas Features", local, null, null, redoIndex: 2));
        Assert.Equal("noctua/novas-features/2026-12-22-0930-exportar-csv-r3", BranchNames.Build("Novas Features", local, 0, "Exportar CSV", redoIndex: 3));
        Assert.Equal("noctua/novas-features/2026-12-22-0930-2", BranchNames.Build("Novas Features", local, 1, null));
    }

    /// <summary>Retoma <paramref name="from"/> em "plano", roda a etapa de verdade e termina a nova execução.</summary>
    private static Run ResumedAndRan(Run from)
    {
        var resumed = Resume(from, Linear, "plano");
        resumed.Queue(T);
        resumed.Start(T);
        var step = resumed.BeginStep(Guid.NewGuid(), "plano", null, T).Value;
        resumed.CompleteStep(step.Id, StepRunState.Succeeded, new StepOutput("refeito"), null, T);
        resumed.Finish(RunState.Completed, null, T);
        return resumed;
    }

    [Fact]
    public void The_redo_index_counts_the_runs_that_really_ran_the_step()
    {
        var original = Complete();
        var first = ResumedAndRan(original);
        var second = ResumedAndRan(first);

        Assert.Equal(1, BranchNames.RedoIndex("plano", null, [original]));
        Assert.Equal(2, BranchNames.RedoIndex("plano", null, [first, original]));
        Assert.Equal(3, BranchNames.RedoIndex("plano", null, [second, first, original]));
        // A pesquisa só foi reaproveitada nas retomadas: continua na primeira vez.
        Assert.Equal(1, BranchNames.RedoIndex("pesquisa", null, [second, first, original]));
    }
}
