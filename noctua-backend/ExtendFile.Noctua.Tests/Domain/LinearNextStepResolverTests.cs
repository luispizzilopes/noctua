using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using static ExtendFile.Noctua.Tests.Support.RunTestData;

namespace ExtendFile.Noctua.Tests.Domain;

public class LinearNextStepResolverTests
{
    private static readonly DateTime Now = ExtendFile.Noctua.Tests.Support.FakeClock.DefaultNow;
    private readonly LinearNextStepResolver _resolver = new();

    private static AutomationDocument TwoSteps() => Doc(steps: [Step("pesquisa", links: [Link("plano")]), Step("plano")]);

    private static ExtendFile.Noctua.Domain.Modules.Execution.Aggregates.Run RunAfter(string stepKey)
    {
        var run = InState(RunState.Running);
        var step = run.BeginStep(Guid.NewGuid(), stepKey, null, Now).Value;
        run.CompleteStep(step.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);
        return run;
    }

    [Fact]
    public void Entry_step_is_the_one_no_link_reaches()
    {
        var definition = Doc(steps: [Step("plano"), Step("inicio", links: [Link("plano")])]);

        Assert.Equal("inicio", RunFlow.EntryStep(definition)!.Key);
    }

    [Fact]
    public void Follows_the_unconditional_link()
    {
        var next = _resolver.Resolve(TwoSteps(), RunAfter("pesquisa"));

        Assert.Equal(NextActionKind.RunStep, next.Kind);
        Assert.Equal("plano", next.StepKey);
    }

    [Fact]
    public void Last_step_finishes_the_run_as_completed()
    {
        var next = _resolver.Resolve(TwoSteps(), RunAfter("plano"));

        Assert.Equal(NextActionKind.Finish, next.Kind);
        Assert.Equal(RunState.Completed, next.FinalState);
    }

    [Fact]
    public void After_an_optional_failure_the_end_is_completed_with_failures()
    {
        var run = RunAfter("plano");
        run.RecordOptionalFailure();

        Assert.Equal(RunState.CompletedWithFailures, _resolver.Resolve(TwoSteps(), run).FinalState);
    }

    [Fact]
    public void Conditional_links_are_not_followed_by_the_linear_resolver()
    {
        var definition = Doc(steps:
        [
            Step("pesquisa", links: [Link("plano", Condition.OnField("n", ExtendFile.Noctua.Domain.Modules.Automation.Enums.ConditionOperator.GreaterThan, "1"))]),
            Step("plano")
        ]);

        Assert.Equal(NextActionKind.Finish, _resolver.Resolve(definition, RunAfter("pesquisa")).Kind);
    }

    [Fact]
    public void Only_steps_that_write_hold_the_workspace()
    {
        var reading = Step("a", type: ExtendFile.Noctua.Domain.Modules.Automation.Enums.ActionType.WebResearch, workspaceId: RepoId);
        var code = Step("b", type: ExtendFile.Noctua.Domain.Modules.Automation.Enums.ActionType.Code, workspaceId: RepoId);
        var noWorkspace = Step("c", type: ExtendFile.Noctua.Domain.Modules.Automation.Enums.ActionType.Code);

        Assert.Null(RunFlow.WritableWorkspace(reading));
        Assert.Equal(RepoId, RunFlow.WritableWorkspace(code));
        Assert.Null(RunFlow.WritableWorkspace(noWorkspace));
    }
}
