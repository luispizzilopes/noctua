using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.RunTestData;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Política de aprovação: ação ao expirar, regra de segurança do destino e prorrogação (RN-S26 a RN-S28).</summary>
public class ApprovalPolicyTests
{
    private static readonly ApprovalPolicy Follow = new(ExpiryAction.Continue);

    private static PermissionSet Permissions(bool write = false, bool delete = false, bool web = false, string[]? commands = null,
        string[]? mcp = null, bool push = false)
        => PermissionSet.Create(write, delete, web, null, commands, mcp, push, "p").Value;

    private static List<string> Problems(ApprovalPolicy policy, ActionType type, PermissionSet permissions, bool unrestricted = false)
        => policy.ValidateFor("Plano", type, permissions, unrestricted, "l").Select(e => e.Code).ToList();

    // ---------- 1.1 política e destino

    [Fact]
    public void The_default_policy_expires_and_allows_three_extensions()
    {
        Assert.Equal(ExpiryAction.Expire, ApprovalPolicy.Default.OnExpire);
        Assert.Equal(3, ApprovalPolicy.Default.MaxExtensions);
        Assert.True(ApprovalPolicy.Default.IsDefault);
        Assert.False(Follow.IsDefault);
    }

    [Fact]
    public void Following_on_expiry_is_accepted_when_the_target_only_reads_or_searches_the_web()
    {
        Assert.Empty(Problems(Follow, ActionType.Planning, PermissionSet.Blocked));
        Assert.Empty(Problems(Follow, ActionType.WebResearch, Permissions(web: true)));
    }

    [Theory]
    [InlineData("write")]
    [InlineData("delete")]
    [InlineData("commands")]
    [InlineData("push")]
    [InlineData("mcp")]
    public void Following_on_expiry_is_refused_when_the_target_has_an_external_effect(string effect)
    {
        var permissions = effect switch
        {
            "write" => Permissions(write: true),
            "delete" => Permissions(delete: true),
            "commands" => Permissions(commands: ["git"]),
            "push" => Permissions(push: true),
            _ => Permissions(mcp: ["Google Sheets"])
        };

        Assert.Equal(["l.onExpire"], Problems(Follow, ActionType.Free, permissions));
    }

    [Fact]
    public void Unrestricted_and_email_targets_never_follow_on_their_own()
    {
        Assert.Equal(["l.onExpire"], Problems(Follow, ActionType.Free, PermissionSet.Blocked, unrestricted: true));
        Assert.Equal(["l.onExpire"], Problems(Follow, ActionType.Email, PermissionSet.Blocked));
    }

    [Fact]
    public void Expiring_is_always_accepted_whatever_the_target_does()
        => Assert.Empty(Problems(ApprovalPolicy.Default, ActionType.Code, Permissions(write: true, commands: ["git"], push: true)));

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void The_extension_limit_must_stay_in_range(int limit)
        => Assert.Equal(["l.maxExtensions"], Problems(new ApprovalPolicy(ExpiryAction.Expire, limit), ActionType.Planning, PermissionSet.Blocked));

    // ---------- 1.2 aprovação no agregado

    private static Run Awaiting(ApprovalPolicy? policy = null)
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var step = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
        run.CompleteStep(step.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);
        run.RequestApproval(step.Id, "plano", Now.AddHours(24), Now, policy);
        run.ClearDomainEvents();
        return run;
    }

    [Fact]
    public void The_policy_is_copied_to_the_approval_when_it_is_requested()
    {
        var approval = Awaiting(new ApprovalPolicy(ExpiryAction.Continue, 1)).PendingApproval!;

        Assert.Equal(ExpiryAction.Continue, approval.OnExpire);
        Assert.Equal(1, approval.MaxExtensions);
        Assert.Equal(0, approval.ExtensionCount);
    }

    [Fact]
    public void Without_a_policy_the_approval_expires_by_default()
        => Assert.Equal(ExpiryAction.Expire, Awaiting().PendingApproval!.OnExpire);

    [Fact]
    public void Auto_approving_records_the_decision_and_puts_the_run_back_in_the_queue()
    {
        var run = Awaiting(Follow);

        var result = run.AutoApproveOnExpiry(Now.AddHours(24));

        Assert.False(result.IsError);
        Assert.Equal(RunState.Queued, run.State);
        var approval = Assert.Single(run.Approvals);
        Assert.Equal(ApprovalDecision.AutoApproved, approval.Decision);
        Assert.Equal("prazo vencido", approval.Comment);
        Assert.Equal(ApprovalDecision.AutoApproved, Assert.Single(run.DomainEvents.OfType<ApprovalResolved>()).Decision);
    }

    [Fact]
    public void Auto_approving_twice_does_not_duplicate_the_transition()
    {
        var run = Awaiting(Follow);
        run.AutoApproveOnExpiry(Now.AddHours(24));
        run.ClearDomainEvents();

        var second = run.AutoApproveOnExpiry(Now.AddHours(24));

        Assert.Equal("Run.NotAwaitingApproval", second.FirstError.Code);
        Assert.Empty(run.DomainEvents);
        Assert.Single(run.Approvals);
    }

    [Fact]
    public void Extending_moves_the_deadline_and_releases_a_new_one_hour_warning()
    {
        var run = Awaiting();
        Assert.True(run.WarnApprovalExpiring(Now.AddHours(23)));
        run.ClearDomainEvents();

        var result = run.ExtendApproval(TimeSpan.FromHours(24), Now.AddHours(22));

        Assert.False(result.IsError);
        var approval = run.PendingApproval!;
        Assert.Equal(Now.AddHours(48), approval.ExpiresAtUtc);
        Assert.Equal(1, approval.ExtensionCount);
        Assert.Null(approval.WarnedAtUtc);
        Assert.Equal(Now.AddHours(48), Assert.Single(run.DomainEvents.OfType<ApprovalExtended>()).ExpiresAtUtc);
        Assert.True(run.WarnApprovalExpiring(Now.AddHours(47.5)));
    }

    [Fact]
    public void Extending_an_overdue_deadline_counts_from_now()
    {
        var run = Awaiting();

        run.ExtendApproval(TimeSpan.FromHours(1), Now.AddHours(30));

        Assert.Equal(Now.AddHours(31), run.PendingApproval!.ExpiresAtUtc);
    }

    [Fact]
    public void Extending_past_the_limit_is_a_business_error()
    {
        var run = Awaiting(new ApprovalPolicy(ExpiryAction.Expire, 3));
        for (var i = 0; i < 3; i++)
            Assert.False(run.ExtendApproval(TimeSpan.FromHours(1), Now).IsError);

        var fourth = run.ExtendApproval(TimeSpan.FromHours(1), Now);

        Assert.Equal("Run.ApprovalExtensionLimitReached", fourth.FirstError.Code);
        Assert.Equal(3, run.PendingApproval!.ExtensionCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(60 * 24 * 31)]
    public void The_extension_must_be_between_one_minute_and_thirty_days(int minutes)
        => Assert.Equal("extension", Awaiting().ExtendApproval(TimeSpan.FromMinutes(minutes), Now).FirstError.Code);

    [Fact]
    public void Extending_a_decided_approval_is_refused()
    {
        var approved = Awaiting();
        approved.Approve(null, Now);
        var expired = Awaiting();
        expired.ExpireApproval(Now.AddHours(24));
        var rejected = Awaiting();
        rejected.RejectAndEnd(null, Now);

        Assert.Equal("Run.NotAwaitingApproval", approved.ExtendApproval(TimeSpan.FromHours(1), Now).FirstError.Code);
        Assert.Equal("Run.NotAwaitingApproval", expired.ExtendApproval(TimeSpan.FromHours(1), Now).FirstError.Code);
        Assert.Equal("Run.NotAwaitingApproval", rejected.ExtendApproval(TimeSpan.FromHours(1), Now).FirstError.Code);
    }
}
