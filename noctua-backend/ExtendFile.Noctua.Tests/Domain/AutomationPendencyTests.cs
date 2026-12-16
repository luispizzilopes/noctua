using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Pendências deixadas por uma importação (RN-A13, RN-A14): bloqueiam a ativação até serem resolvidas.</summary>
public class AutomationPendencyTests
{
    private static readonly WorkspaceInfo Repo = new("Kerdos", "/work/kerdos", WorkspaceKind.Repository, true);
    private static readonly WorkspaceInfo Folder = new("Planilhas", "/work/planilhas", WorkspaceKind.Folder, true);

    /// <summary>Automação como a importação a deixa: etapa de código sem espaço, uma etapa que cita um segredo.</summary>
    private static AutomationAggregate Imported()
    {
        var automation = Create(Doc(steps:
        [
            Step("pesquisa", "Pesquisa", instruction: "Use {segredos.GITHUB_TOKEN}.", links: [Link("codigo")]),
            Step("codigo", "Código", type: ActionType.Code)
        ]));
        automation.SetPendencies(
        [
            new PendencySpec(PendencyKind.Workspace, "Kerdos", WorkspaceKind.Repository, ["codigo"]),
            new PendencySpec(PendencyKind.Secret, "GITHUB_TOKEN", null, ["pesquisa"])
        ], Now);
        return automation;
    }

    private static ActivationContext Ready() => Activation(secrets: ["GITHUB_TOKEN"]);

    private static AutomationAggregate WithWorkspaceResolved(AutomationAggregate automation)
    {
        var pendency = automation.Pendencies.Single(p => p.Kind == PendencyKind.Workspace);
        Assert.False(automation.ResolveWorkspacePendency(pendency.Id, RepoId, Rules().Workspaces[RepoId], Now).IsError);
        return automation;
    }

    [Fact]
    public void An_unresolved_pendency_blocks_activation_citing_it()
    {
        var automation = Imported();

        var result = automation.Activate(Ready());

        Assert.True(result.IsError);
        var messages = result.Errors.Where(e => e.Code == "pendencies").Select(e => e.Description).ToArray();
        Assert.Equal(2, messages.Length);
        Assert.Contains(messages, m => m.Contains("espaço de trabalho \"Kerdos\" (repositório)"));
        Assert.Contains(messages, m => m.Contains("segredo GITHUB_TOKEN"));
        Assert.Equal(AutomationStatus.Draft, automation.Status);
    }

    [Fact]
    public void Resolving_the_workspace_assigns_it_to_the_affected_steps_and_clears_the_pendency()
    {
        var automation = Imported();
        var pendency = automation.Pendencies.Single(p => p.Kind == PendencyKind.Workspace);

        var result = automation.ResolveWorkspacePendency(pendency.Id, RepoId, Rules().Workspaces[RepoId], Now.AddHours(1));

        Assert.False(result.IsError);
        Assert.Equal(RepoId, automation.Steps.Single(s => s.Key == "codigo").WorkspaceId);
        Assert.Null(automation.Steps.Single(s => s.Key == "pesquisa").WorkspaceId);
        Assert.DoesNotContain(automation.Pendencies, p => p.Kind == PendencyKind.Workspace);
        Assert.Equal(Now.AddHours(1), automation.UpdatedAtUtc);
    }

    [Fact]
    public void A_pendency_that_expects_a_repository_refuses_a_plain_folder()
    {
        var automation = Imported();
        var pendency = automation.Pendencies.Single(p => p.Kind == PendencyKind.Workspace);

        var result = automation.ResolveWorkspacePendency(pendency.Id, FolderId, Folder, Now);

        Assert.Contains("repositório", Assert.Single(result.Errors).Description);
        Assert.Contains(automation.Pendencies, p => p.Id == pendency.Id);
        Assert.Null(automation.Steps.Single(s => s.Key == "codigo").WorkspaceId);
    }

    [Fact]
    public void A_pendency_that_expects_a_folder_accepts_a_repository_and_unknown_workspaces_are_refused()
    {
        var automation = Create(Doc(steps: [Step("a")]));
        automation.SetPendencies([new PendencySpec(PendencyKind.Workspace, "Planilhas", WorkspaceKind.Folder, ["a"])], Now);
        var id = automation.Pendencies.Single().Id;

        Assert.True(automation.ResolveWorkspacePendency(id, Guid.NewGuid(), null, Now).IsError);
        Assert.True(automation.ResolveWorkspacePendency(id, RepoId, Repo with { Available = false }, Now).IsError);
        Assert.False(automation.ResolveWorkspacePendency(id, RepoId, Repo, Now).IsError);
    }

    [Fact]
    public void Resolving_the_secret_needs_it_to_exist_in_the_vault()
    {
        var automation = Imported();
        var pendency = automation.Pendencies.Single(p => p.Kind == PendencyKind.Secret);

        Assert.True(automation.ResolveSecretPendency(pendency.Id, secretExists: false, Now).IsError);
        Assert.Contains(automation.Pendencies, p => p.Id == pendency.Id);

        Assert.False(automation.ResolveSecretPendency(pendency.Id, secretExists: true, Now).IsError);
        Assert.DoesNotContain(automation.Pendencies, p => p.Kind == PendencyKind.Secret);
    }

    [Fact]
    public void Resolving_with_the_wrong_kind_or_an_unknown_pendency_is_refused()
    {
        var automation = Imported();
        var workspace = automation.Pendencies.Single(p => p.Kind == PendencyKind.Workspace);
        var secret = automation.Pendencies.Single(p => p.Kind == PendencyKind.Secret);

        Assert.True(automation.ResolveSecretPendency(workspace.Id, true, Now).IsError);
        Assert.True(automation.ResolveWorkspacePendency(secret.Id, RepoId, Repo, Now).IsError);
        Assert.Equal(AutomationErrors.PendencyNotFound, automation.ResolveSecretPendency(Guid.NewGuid(), true, Now).FirstError);
        Assert.Equal(AutomationErrors.PendencyNotFound, automation.ResolveWorkspacePendency(Guid.NewGuid(), RepoId, Repo, Now).FirstError);
        Assert.Equal(2, automation.Pendencies.Count);
    }

    [Fact]
    public void After_every_pendency_is_resolved_the_activation_goes_through()
    {
        var automation = WithWorkspaceResolved(Imported());
        var secret = automation.Pendencies.Single();
        automation.ResolveSecretPendency(secret.Id, true, Now);

        var result = automation.Activate(Ready());

        Assert.False(result.IsError, result.IsError ? string.Join("; ", result.Errors.Select(e => $"{e.Code}: {e.Description}")) : "");
        Assert.Equal(AutomationStatus.Active, automation.Status);
        Assert.Empty(automation.Pendencies);
    }

    [Fact]
    public void Editing_the_instruction_so_it_no_longer_cites_the_secret_drops_that_pendency()
    {
        var automation = Imported();
        var document = automation.ToDocument();

        automation.Update(document with { Steps = [document.Steps![0] with { Instruction = "Sem segredo." }, document.Steps[1]] }, Rules());

        Assert.DoesNotContain(automation.Pendencies, p => p.Kind == PendencyKind.Secret);
        Assert.Contains(automation.Pendencies, p => p.Kind == PendencyKind.Workspace);
    }

    [Fact]
    public void Choosing_the_workspace_by_editing_the_step_also_clears_the_workspace_pendency()
    {
        var automation = Imported();
        var document = automation.ToDocument();

        var result = automation.Update(document with { Steps = [document.Steps![0], document.Steps[1] with { WorkspaceId = RepoId }] }, Rules());

        Assert.False(result.IsError);
        Assert.DoesNotContain(automation.Pendencies, p => p.Kind == PendencyKind.Workspace);
    }

    [Fact]
    public void Renaming_an_affected_step_keeps_the_pendency_attached_to_it()
    {
        var automation = Imported();
        var document = automation.ToDocument();
        var renamed = document with { Steps = [document.Steps![0] with { Links = [Link("implementar")] }, document.Steps[1] with { Key = "implementar" }] };

        var result = automation.Update(renamed, Rules());

        Assert.False(result.IsError);
        Assert.Equal(["implementar"], automation.Pendencies.Single(p => p.Kind == PendencyKind.Workspace).StepKeys);
    }

    [Fact]
    public void Setting_pendencies_replaces_the_previous_ones()
    {
        var automation = Imported();

        automation.SetPendencies([new PendencySpec(PendencyKind.Secret, "OUTRO", null, ["pesquisa"])], Now);

        Assert.Equal("OUTRO", Assert.Single(automation.Pendencies).Key);
    }

    [Fact]
    public void Returning_to_draft_works_from_active_paused_and_suspended_but_not_from_archived()
    {
        var active = CreateActive();
        var paused = CreateActive();
        paused.Pause(Now);
        var suspended = CreateActive();
        suspended.Suspend(Now);
        var archived = CreateActive();
        archived.Archive(Now);

        Assert.False(active.ReturnToDraft(Now).IsError);
        Assert.False(paused.ReturnToDraft(Now).IsError);
        Assert.False(suspended.ReturnToDraft(Now).IsError);
        Assert.True(archived.ReturnToDraft(Now).IsError);
        Assert.Equal(AutomationStatus.Draft, active.Status);
        Assert.True(active.EverActivated);
    }

    [Fact]
    public void A_pre_assigned_identity_is_kept_on_creation()
    {
        var id = Guid.NewGuid();

        var automation = AutomationAggregate.Create(Doc(), Rules(), id).Value;

        Assert.Equal(id, automation.Id);
    }
}
