using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>A política viaja no documento da automação e é validada ao salvar e ao ativar (RN-S26, RN-S27, RN-A05).</summary>
public class ApprovalPolicyAuthoringTests
{
    private static readonly ApprovalPolicy Follow = new(ExpiryAction.Continue, 2);

    private static AutomationDocument WithLink(LinkDocument link, PermissionSet? targetPermissions = null, ActionType targetType = ActionType.WebResearch)
        => Doc(steps:
        [
            Step("pesquisa", links: [link]),
            Step("plano", type: targetType) with { Permissions = targetPermissions }
        ]);

    private static string[] SaveErrors(AutomationDocument document)
    {
        var result = AutomationAggregate.Create(document, Rules());
        return result.IsError ? result.Errors.Select(e => e.Code).ToArray() : [];
    }

    [Fact]
    public void Following_on_expiry_is_refused_when_the_target_writes_files()
    {
        var write = PermissionSet.Create(true, false, false, null, null, null, false, "p").Value;

        var codes = SaveErrors(WithLink(new LinkDocument("plano", RequiresApproval: true, ApprovalPolicy: Follow), write));

        Assert.Equal(["steps[0].links[0].approvalPolicy.onExpire"], codes);
    }

    [Fact]
    public void Following_on_expiry_is_accepted_for_a_read_only_target_and_survives_the_document_round_trip()
    {
        var automation = Create(WithLink(new LinkDocument("plano", RequiresApproval: true, ApprovalPolicy: Follow)));

        var link = Assert.Single(automation.ToDocument().Steps![0].Links!);

        Assert.True(link.RequiresApproval);
        Assert.Equal(Follow, link.ApprovalPolicy);
    }

    [Fact]
    public void The_default_policy_is_not_written_back_to_the_document()
    {
        var automation = Create(WithLink(new LinkDocument("plano", RequiresApproval: true)));

        Assert.Null(Assert.Single(automation.ToDocument().Steps![0].Links!).ApprovalPolicy);
    }

    [Fact]
    public void A_custom_policy_without_approval_on_the_link_is_refused()
    {
        var codes = SaveErrors(WithLink(new LinkDocument("plano", RequiresApproval: false, ApprovalPolicy: Follow)));

        Assert.Equal(["steps[0].links[0].approvalPolicy"], codes);
    }

    [Fact]
    public void Activation_accepts_a_valid_policy_and_reports_nothing_about_it()
    {
        var automation = Create(WithLink(new LinkDocument("plano", RequiresApproval: true, ApprovalPolicy: Follow)));

        Assert.DoesNotContain(automation.GetActivationProblems(Activation()), e => e.Code.Contains("approvalPolicy"));
    }

    [Fact]
    public void Following_on_expiry_to_an_email_step_is_refused()
    {
        var codes = SaveErrors(WithLink(new LinkDocument("plano", RequiresApproval: true, ApprovalPolicy: Follow), targetType: ActionType.Email));

        Assert.Contains("steps[0].links[0].approvalPolicy.onExpire", codes);
    }

    [Fact]
    public void Planning_writes_its_plan_file_so_it_cannot_follow_on_its_own()
    {
        var codes = SaveErrors(WithLink(new LinkDocument("plano", RequiresApproval: true, ApprovalPolicy: Follow), targetType: ActionType.Planning));

        Assert.Contains("steps[0].links[0].approvalPolicy.onExpire", codes);
    }
}
