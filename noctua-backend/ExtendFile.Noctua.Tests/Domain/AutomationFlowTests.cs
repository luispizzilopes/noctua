using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Regras de grafo (FlowGraphValidator) exercitadas pelo próprio agregado: o que é recusado ao salvar.</summary>
public class FlowGraphTests
{
    private static string[] Codes(AutomationDocument document)
    {
        var result = AutomationAggregate.Create(document, Rules());
        return result.IsError ? result.Errors.Select(e => e.Code).ToArray() : [];
    }

    private static AutomationDocument Flow(params StepDocument[] steps) => Doc(steps: steps);

    [Fact]
    public void Linear_flow_is_accepted()
        => Assert.Empty(Codes(Flow(
            Step("a", links: [Link("b")]), Step("b", links: [Link("c")]), Step("c"))));

    [Fact]
    public void Branches_that_rejoin_in_a_common_step_are_accepted()
        => Assert.Empty(Codes(Flow(
            Step("pesquisa", links: [Link("plano"), Link("ideia")]),
            Step("plano", links: [Link("resumo")]),
            Step("ideia", links: [Link("resumo")]),
            Step("resumo"))));

    [Fact]
    public void A_loop_back_to_an_earlier_step_is_refused_citing_the_steps_of_the_cycle()
    {
        var result = AutomationAggregate.Create(Flow(
            Step("pesquisa", "Pesquisa", links: [Link("plano")]),
            Step("plano", "Plano", links: [Link("pesquisa")])), Rules());

        var error = Assert.Single(result.Errors, e => e.Description.Contains("laço"));
        Assert.Contains("Pesquisa → Plano → Pesquisa", error.Description);
    }

    [Fact]
    public void A_step_linking_to_itself_is_a_cycle()
        => Assert.Contains(Codes(Flow(Step("a", links: [Link("a")]))), c => c.StartsWith("steps["));

    [Fact]
    public void More_than_one_initial_step_is_refused()
    {
        var result = AutomationAggregate.Create(Flow(Step("a"), Step("b")), Rules());

        Assert.Contains(result.Errors, e => e.Code == "steps" && e.Description.Contains("uma só etapa inicial"));
    }

    [Fact]
    public void A_cycle_detached_from_the_initial_step_leaves_steps_unreachable_and_is_refused()
    {
        var codes = Codes(Flow(
            Step("a"),
            Step("b", links: [Link("c")]), Step("c", links: [Link("b")])));

        Assert.NotEmpty(codes);
    }

    [Fact]
    public void Link_to_an_unknown_step_is_refused_with_its_path()
        => Assert.Contains("steps[0].links[0].to", Codes(Flow(Step("a", links: [Link("fantasma")]))));

    [Fact]
    public void Otherwise_must_be_unique_and_last()
    {
        var notLast = Codes(Flow(
            Step("a", links: [Link("b", Condition.Otherwise), Link("c", Condition.OnStatus(StatusConditionValue.Success))]),
            Step("b"), Step("c")));
        var twice = Codes(Flow(
            Step("a", links: [Link("b", Condition.Otherwise), Link("c", Condition.Otherwise)]),
            Step("b"), Step("c")));
        var fine = Codes(Flow(
            Step("a", links: [Link("b", Condition.OnStatus(StatusConditionValue.Success)), Link("c", Condition.Otherwise)]),
            Step("b"), Step("c")));

        Assert.Contains("steps[0].links[0].condition", notLast);
        Assert.Contains("steps[0].links[1].condition", twice);
        Assert.Empty(fine);
    }

    [Fact]
    public void Field_condition_needs_the_field_on_the_source_step()
    {
        var rating = new ReturnField("relevancia", ReturnFieldType.Number, 0, 10);
        var condition = Condition.OnField("relevancia", ConditionOperator.GreaterThanOrEqual, "7");

        var missing = Codes(Flow(Step("a", links: [Link("b", condition)]), Step("b")));
        var present = Codes(Flow(Step("a", fields: [rating], links: [Link("b", condition)]), Step("b")));

        Assert.Contains("steps[0].links[0].condition", missing);
        Assert.Empty(present);
    }

    [Theory]
    [InlineData(ReturnFieldType.Number, ConditionOperator.GreaterThan, "abc", true)]
    [InlineData(ReturnFieldType.Number, ConditionOperator.Contains, "1", true)]
    [InlineData(ReturnFieldType.Number, ConditionOperator.LessThan, "3.5", false)]
    [InlineData(ReturnFieldType.Boolean, ConditionOperator.GreaterThan, "true", true)]
    [InlineData(ReturnFieldType.Boolean, ConditionOperator.Equals, "talvez", true)]
    [InlineData(ReturnFieldType.Boolean, ConditionOperator.Equals, "true", false)]
    [InlineData(ReturnFieldType.Text, ConditionOperator.Contains, "x", false)]
    [InlineData(ReturnFieldType.Text, ConditionOperator.GreaterThan, "x", true)]
    [InlineData(ReturnFieldType.TextList, ConditionOperator.Contains, "x", false)]
    [InlineData(ReturnFieldType.TextList, ConditionOperator.Equals, "x", true)]
    [InlineData(ReturnFieldType.ObjectList, ConditionOperator.Contains, "x", true)]
    public void Operators_and_values_must_fit_the_field_type(ReturnFieldType type, ConditionOperator op, string value, bool refused)
    {
        var field = new ReturnField("campo", type);

        var codes = Codes(Flow(
            Step("a", fields: [field], links: [Link("b", Condition.OnField("campo", op, value))]), Step("b")));

        Assert.Equal(refused, codes.Contains("steps[0].links[0].condition"));
    }

    [Fact]
    public void Natural_language_and_status_conditions_need_no_field()
        => Assert.Empty(Codes(Flow(
            Step("a", links: [Link("b", Condition.Ask("Achou algo?")), Link("c", Condition.OnStatus(StatusConditionValue.Failure))]),
            Step("b"), Step("c"))));

    [Fact]
    public void Two_links_to_the_same_step_are_refused()
        => Assert.Contains("steps[0].links[1].to", Codes(Flow(Step("a", links: [Link("b"), Link("b")]), Step("b"))));

    // ---------- repetição

    private static readonly ReturnField Items = new("features", ReturnFieldType.TextList);

    [Fact]
    public void Repeat_over_a_list_of_a_previous_step_is_accepted()
        => Assert.Empty(Codes(Flow(
            Step("pesquisa", fields: [Items], links: [Link("pr")]),
            Step("pr", repeat: new RepeatSettings("pesquisa", "features")))));

    [Fact]
    public void Repeat_over_a_number_field_is_refused()
        => Assert.Contains("steps[1].repeat.field", Codes(Flow(
            Step("pesquisa", fields: [new ReturnField("features", ReturnFieldType.Number)], links: [Link("pr")]),
            Step("pr", repeat: new RepeatSettings("pesquisa", "features")))));

    [Fact]
    public void Repeat_source_must_be_a_previous_step_that_exists_and_defines_the_field()
    {
        var notPrevious = Codes(Flow(
            Step("a", links: [Link("b")], repeat: new RepeatSettings("b", "features")), Step("b", fields: [Items])));
        var unknown = Codes(Flow(Step("a", links: [Link("b")]), Step("b", repeat: new RepeatSettings("nada", "x"))));
        var noField = Codes(Flow(
            Step("a", fields: [Items], links: [Link("b")]), Step("b", repeat: new RepeatSettings("a", "outro"))));

        Assert.Contains("steps[0].repeat.sourceStepKey", notPrevious);
        Assert.Contains("steps[1].repeat.sourceStepKey", unknown);
        Assert.Contains("steps[1].repeat.field", noField);
    }

    [Fact]
    public void Repeat_block_can_end_at_a_later_step_inside_the_block()
        => Assert.Empty(Codes(Flow(
            Step("pesquisa", fields: [Items], links: [Link("plano")]),
            Step("plano", links: [Link("pr")], repeat: new RepeatSettings("pesquisa", "features", EndStepKey: "pr")),
            Step("pr", links: [Link("resumo")]),
            Step("resumo"))));

    [Fact]
    public void Repeat_block_end_must_be_reachable_from_its_start()
        => Assert.Contains("steps[1].repeat.endStepKey", Codes(Flow(
            Step("pesquisa", fields: [Items], links: [Link("plano"), Link("outro")]),
            Step("plano", repeat: new RepeatSettings("pesquisa", "features", EndStepKey: "outro")),
            Step("outro"))));

    [Fact]
    public void A_branch_leaving_the_repeat_block_early_is_refused()
        => Assert.Contains("steps[1].repeat.endStepKey", Codes(Flow(
            Step("pesquisa", fields: [Items], links: [Link("plano")]),
            Step("plano", links: [Link("meio"), Link("fora")], repeat: new RepeatSettings("pesquisa", "features", EndStepKey: "fim")),
            Step("meio", links: [Link("fim")]),
            Step("fim"),
            Step("fora"))));

    [Fact]
    public void Max_items_outside_the_range_is_refused()
        => Assert.Contains("steps[1].repeat.maxItems", Codes(Flow(
            Step("pesquisa", fields: [Items], links: [Link("pr")]),
            Step("pr", repeat: new RepeatSettings("pesquisa", "features", MaxItems: 0)))));
}

public class ChainCycleDetectorTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();

    private static ChainNode Node(string name, params Guid[] sources) => new(name, sources);

    [Fact]
    public void No_chaining_means_no_cycle()
        => Assert.Null(ChainCycleDetector.FindCycle(new Dictionary<Guid, ChainNode> { [A] = Node("A"), [B] = Node("B", A) }));

    [Fact]
    public void Direct_cycle_is_found()
    {
        var cycle = ChainCycleDetector.FindCycle(new Dictionary<Guid, ChainNode> { [A] = Node("A", B), [B] = Node("B", A) });

        Assert.NotNull(cycle);
        Assert.Equal(cycle![0], cycle[^1]);
        Assert.Equal(["A", "B"], cycle.Take(2).Order().ToArray());
    }

    [Fact]
    public void Indirect_cycle_cites_every_automation_in_it()
    {
        // A dispara B, B dispara C e C dispara A.
        var cycle = ChainCycleDetector.FindCycle(new Dictionary<Guid, ChainNode>
        {
            [A] = Node("A", C), [B] = Node("B", A), [C] = Node("C", B)
        });

        Assert.NotNull(cycle);
        Assert.Equal(cycle![0], cycle[^1]);
        Assert.Equal(["A", "B", "C"], cycle.Take(3).Order().ToArray());
    }

    [Fact]
    public void A_chain_that_only_fans_out_is_not_a_cycle()
        => Assert.Null(ChainCycleDetector.FindCycle(new Dictionary<Guid, ChainNode>
        {
            [A] = Node("A"), [B] = Node("B", A), [C] = Node("C", A, B)
        }));
}
