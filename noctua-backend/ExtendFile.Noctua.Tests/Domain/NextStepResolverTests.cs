using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using static ExtendFile.Noctua.Tests.Support.RunTestData;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>A decisão do próximo passo (RN-S06, RN-S07, RN-S14, RN-S15) e o estado final, sem I/O.</summary>
public class NextStepResolverTests
{
    private static readonly DateTime Now = ExtendFile.Noctua.Tests.Support.FakeClock.DefaultNow;
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    private readonly NextStepResolver _resolver = new();

    private static NextStepContext At(DateTime utc, TimeZoneInfo? zone = null, string? from = null, Guid? stepRunId = null)
        => new(utc, zone ?? Utc, from, stepRunId);

    private static Condition Relevance(ConditionOperator op, string value) => Condition.OnField("relevancia", op, value);

    /// <summary>"Novas features do Kerdos": Pesquisa → (≥ 7 → Plano com aprovação) (≥ 4 → Registrar ideia) (caso contrário → Arquivar).</summary>
    private static AutomationDocument Kerdos(bool withOtherwise = true) => Doc(steps:
    [
        Step("pesquisa", "Pesquisa", links:
        [
            new LinkDocument("plano", Relevance(ConditionOperator.GreaterThanOrEqual, "7"), RequiresApproval: true),
            new LinkDocument("ideia", Relevance(ConditionOperator.GreaterThanOrEqual, "4")),
            ..(withOtherwise ? [new LinkDocument("arquivar", Condition.Otherwise)] : Array.Empty<LinkDocument>())
        ]),
        Step("plano"), Step("ideia"), Step("arquivar")
    ]);

    /// <summary>Execução que acabou de concluir <paramref name="stepKey"/>, com as condições da etapa já avaliadas.</summary>
    private static Run After(string stepKey, params (int Link, bool Result)[] evaluations)
    {
        var run = InState(RunState.Running);
        var stepRun = run.BeginStep(Guid.NewGuid(), stepKey, null, Now).Value;
        run.CompleteStep(stepRun.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);
        run.RecordEvaluations(stepRun.Id, evaluations.Select(e => new EvaluationRecord(e.Link, ConditionKind.Field, e.Result, null)), Now);
        return run;
    }

    // ---------- ordem das saídas

    [Fact]
    public void Entry_step_is_the_one_no_link_reaches()
        => Assert.Equal("inicio", RunFlow.EntryStep(Doc(steps: [Step("plano"), Step("inicio", links: [Link("plano")])]))!.Key);

    [Fact]
    public void Follows_the_unconditional_link_and_finishes_completed_at_the_last_step()
    {
        var definition = Doc(steps: [Step("pesquisa", links: [Link("plano")]), Step("plano")]);

        var next = _resolver.Resolve(definition, After("pesquisa"), At(Now));
        var last = _resolver.Resolve(definition, After("plano"), At(Now));

        Assert.Equal((NextActionKind.RunStep, "plano"), (next.Kind, next.StepKey));
        Assert.Equal((NextActionKind.Finish, RunState.Completed), (last.Kind, last.FinalState));
    }

    [Fact]
    public void Relevance_7_follows_the_first_link_and_asks_for_approval()
    {
        var next = _resolver.Resolve(Kerdos(), After("pesquisa", (0, true)), At(Now));

        Assert.Equal((NextActionKind.RequestApproval, "plano"), (next.Kind, next.StepKey));
    }

    [Fact]
    public void Relevance_5_skips_the_first_link_and_follows_the_second()
    {
        var next = _resolver.Resolve(Kerdos(), After("pesquisa", (0, false), (1, true)), At(Now));

        Assert.Equal((NextActionKind.RunStep, "ideia"), (next.Kind, next.StepKey));
    }

    [Fact]
    public void Relevance_2_falls_to_the_otherwise_link()
    {
        var next = _resolver.Resolve(Kerdos(), After("pesquisa", (0, false), (1, false)), At(Now));

        Assert.Equal((NextActionKind.RunStep, "arquivar"), (next.Kind, next.StepKey));
    }

    [Fact]
    public void Relevance_2_without_otherwise_finishes_completed_without_action_with_the_reason()
    {
        var next = _resolver.Resolve(Kerdos(withOtherwise: false), After("pesquisa", (0, false), (1, false)), At(Now));

        Assert.Equal(RunState.CompletedWithoutAction, next.FinalState);
        Assert.Equal("nenhuma condição verdadeira após Pesquisa", next.Reason);
    }

    [Fact]
    public void The_first_true_link_wins_even_when_a_later_one_is_also_true()
    {
        var next = _resolver.Resolve(Kerdos(), After("pesquisa", (0, true), (1, true)), At(Now));

        Assert.Equal("plano", next.StepKey);
    }

    [Fact]
    public void A_condition_that_was_never_evaluated_counts_as_false()
    {
        var next = _resolver.Resolve(Kerdos(withOtherwise: false), After("pesquisa"), At(Now));

        Assert.Equal(RunState.CompletedWithoutAction, next.FinalState);
    }

    [Fact]
    public void An_unconditional_link_after_false_conditions_is_always_true()
    {
        var definition = Doc(steps:
        [
            Step("a", links: [new LinkDocument("b", Relevance(ConditionOperator.Equals, "1")), new LinkDocument("c")]),
            Step("b"), Step("c")
        ]);

        Assert.Equal("c", _resolver.Resolve(definition, After("a", (0, false)), At(Now)).StepKey);
    }

    [Fact]
    public void Evaluations_of_another_pass_through_the_step_do_not_count()
    {
        var run = After("pesquisa", (0, true));
        var secondPass = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
        run.CompleteStep(secondPass.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);

        var next = _resolver.Resolve(Kerdos(withOtherwise: false), run, At(Now));

        Assert.Equal(RunState.CompletedWithoutAction, next.FinalState);
    }

    // ---------- atraso e horário de início (RN-S07)

    private static AutomationDocument WithTiming(LinkTiming timing)
        => Doc(steps: [Step("pesquisa", links: [new LinkDocument("plano", Timing: timing)]), Step("plano")]);

    [Fact]
    public void A_delay_waits_until_now_plus_the_delay()
    {
        var next = _resolver.Resolve(WithTiming(new LinkTiming(DelayMinutes: 90)), After("pesquisa"), At(Now));

        Assert.Equal((NextActionKind.Wait, "plano", Now.AddMinutes(90)), (next.Kind, next.StepKey, next.ResumeAtUtc));
    }

    [Fact]
    public void Start_at_waits_until_the_time_when_it_has_not_passed_yet()
    {
        var finished = new DateTime(2026, 12, 16, 1, 20, 0, DateTimeKind.Utc);

        var next = _resolver.Resolve(WithTiming(new LinkTiming(StartAt: "02:00")), After("pesquisa"), At(finished));

        Assert.Equal(NextActionKind.Wait, next.Kind);
        Assert.Equal(new DateTime(2026, 12, 16, 2, 0, 0, DateTimeKind.Utc), next.ResumeAtUtc);
    }

    [Fact]
    public void Start_at_that_already_passed_today_runs_immediately()
    {
        var finished = new DateTime(2026, 12, 16, 2, 10, 0, DateTimeKind.Utc);

        var next = _resolver.Resolve(WithTiming(new LinkTiming(StartAt: "02:00")), After("pesquisa"), At(finished));

        Assert.Equal(NextActionKind.RunStep, next.Kind);
    }

    [Fact]
    public void Start_at_is_read_in_the_automation_time_zone()
    {
        var saoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");   // UTC-3
        var finished = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);       // 09:00 em São Paulo

        var next = _resolver.Resolve(WithTiming(new LinkTiming(StartAt: "10:00")), After("pesquisa"), At(finished, saoPaulo));

        Assert.Equal(new DateTime(2026, 12, 16, 13, 0, 0, DateTimeKind.Utc), next.ResumeAtUtc);
    }

    // ---------- estado final

    [Fact]
    public void Completed_when_every_followed_step_succeeded()
        => Assert.Equal(RunState.Completed, _resolver.Resolve(Doc(steps: [Step("a")]), After("a"), At(Now)).FinalState);

    [Fact]
    public void Completed_with_failures_after_an_optional_failure_even_when_the_path_ends_without_a_condition()
    {
        var run = After("pesquisa", (0, false), (1, false));
        run.RecordOptionalFailure();

        Assert.Equal(RunState.CompletedWithFailures, _resolver.Resolve(Kerdos(withOtherwise: false), run, At(Now)).FinalState);
    }

    [Fact]
    public void Completed_with_failures_when_only_some_items_failed()
    {
        var run = After("a");
        run.BeginRepeat("a", ["x", "y"], 5);
        run.CompleteCurrentItem("ok", null);
        run.AdvanceItem();
        run.FailCurrentItem("quebrou");
        run.AdvanceItem();

        Assert.Equal(RunState.CompletedWithFailures, _resolver.Resolve(Doc(steps: [Step("a")]), run, At(Now)).FinalState);
    }

    [Fact]
    public void Failed_when_every_item_failed()
    {
        var run = After("a");
        run.BeginRepeat("a", ["x", "y", "z"], 5);
        for (var i = 0; i < 3; i++)
        {
            run.FailCurrentItem("quebrou");
            run.AdvanceItem();
        }

        var next = _resolver.Resolve(Doc(steps: [Step("a")]), run, At(Now));

        Assert.Equal(RunState.Failed, next.FinalState);
        Assert.Equal("todos os itens falharam", next.Reason);
    }

    [Fact]
    public void Items_beyond_the_maximum_do_not_count_as_failures_or_successes()
    {
        var run = After("a");
        run.BeginRepeat("a", ["1", "2", "3"], 1);
        run.CompleteCurrentItem("ok", null);
        run.AdvanceItem();

        Assert.Equal(RunState.Completed, _resolver.Resolve(Doc(steps: [Step("a")]), run, At(Now)).FinalState);
    }
}
