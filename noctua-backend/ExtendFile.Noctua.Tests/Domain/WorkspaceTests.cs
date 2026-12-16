using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using ExtendFile.Noctua.Tests.Support;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Tests.Domain;

public class WorkspaceTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;

    private static WorkspaceAggregate NewFolder(string name = "Planilhas", string path = "/home/luis/planilhas")
        => WorkspaceAggregate.Create(name, path, null, WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now).Value;

    private static WorkspaceAggregate NewRepository(string branch = "main")
        => WorkspaceAggregate.Create("Kerdos", "/home/luis/projetos/kerdos", "App financeiro",
            WorkspaceKind.Repository, branch, LocalChangesPolicy.IsolatedCopy, Now).Value;

    [Fact]
    public void Folder_is_created_with_trimmed_fields_and_both_dates_set()
    {
        var result = WorkspaceAggregate.Create("  Planilhas  ", "/home/luis/planilhas", "   ",
            WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.False(result.IsError);
        var workspace = result.Value;
        Assert.NotEqual(Guid.Empty, workspace.Id);
        Assert.Equal("Planilhas", workspace.Name);
        Assert.Null(workspace.Description);
        Assert.Equal(WorkspaceKind.Folder, workspace.Kind);
        Assert.Null(workspace.BaseBranch);
        Assert.Equal(Now, workspace.CreatedAtUtc);
        Assert.Equal(Now, workspace.UpdatedAtUtc);
    }

    [Fact]
    public void Repository_keeps_base_branch_and_policy()
    {
        var workspace = WorkspaceAggregate.Create("Kerdos", "/home/luis/kerdos", "App", WorkspaceKind.Repository,
            " release ", LocalChangesPolicy.Fail, Now).Value;

        Assert.Equal("release", workspace.BaseBranch);
        Assert.Equal(LocalChangesPolicy.Fail, workspace.LocalChangesPolicy);
        Assert.Equal("App", workspace.Description);
    }

    [Fact]
    public void Repository_without_base_branch_is_refused()
    {
        var result = WorkspaceAggregate.Create("Kerdos", "/home/luis/kerdos", null, WorkspaceKind.Repository,
            null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.Equal("Workspace.BaseBranch.Required", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Folder_with_base_branch_is_refused()
    {
        var result = WorkspaceAggregate.Create("Planilhas", "/home/luis/planilhas", null, WorkspaceKind.Folder,
            "main", LocalChangesPolicy.IsolatedCopy, Now);

        Assert.Equal("Workspace.BaseBranch.NotApplicable", Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_name_is_refused(string name)
    {
        var result = WorkspaceAggregate.Create(name, "/home/luis/x", null, WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.Equal("Workspace.Name", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Name_longer_than_the_limit_is_refused_but_the_limit_itself_is_accepted()
    {
        var atLimit = WorkspaceAggregate.Create(new string('a', 100), "/x", null, WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now);
        var over = WorkspaceAggregate.Create(new string('a', 101), "/x", null, WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.False(atLimit.IsError);
        Assert.True(over.IsError);
    }

    [Theory]
    [InlineData("")]
    [InlineData("planilhas")]
    [InlineData("./planilhas")]
    [InlineData("~/planilhas")]
    public void Path_must_be_absolute(string path)
    {
        var result = WorkspaceAggregate.Create("X", path, null, WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.Equal("Workspace.Path.NotAbsolute", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Description_over_500_characters_is_refused()
    {
        var result = WorkspaceAggregate.Create("X", "/x", new string('d', 501), WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.Equal("Workspace.Description", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Undefined_enum_values_are_refused()
    {
        var result = WorkspaceAggregate.Create("X", "/x", null, (WorkspaceKind)99, null, (LocalChangesPolicy)99, Now);

        Assert.Equal(["Workspace.Kind", "Workspace.LocalChangesPolicy"], result.Errors.Select(e => e.Code).Order());
    }

    [Fact]
    public void Every_problem_is_reported_together()
    {
        var result = WorkspaceAggregate.Create("", "relativo", new string('d', 501), WorkspaceKind.Repository, null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.Equal(4, result.Errors.Count);
    }

    [Fact]
    public void Update_changes_fields_and_only_moves_the_updated_date()
    {
        var workspace = NewRepository();
        var later = Now.AddHours(3);

        var result = workspace.Update("Kerdos API", "/home/luis/projetos/kerdos-api", null, WorkspaceKind.Repository,
            "develop", LocalChangesPolicy.Fail, later);

        Assert.False(result.IsError);
        Assert.Equal("Kerdos API", workspace.Name);
        Assert.Equal("/home/luis/projetos/kerdos-api", workspace.Path);
        Assert.Null(workspace.Description);
        Assert.Equal("develop", workspace.BaseBranch);
        Assert.Equal(LocalChangesPolicy.Fail, workspace.LocalChangesPolicy);
        Assert.Equal(Now, workspace.CreatedAtUtc);
        Assert.Equal(later, workspace.UpdatedAtUtc);
    }

    [Fact]
    public void Update_can_turn_a_repository_into_a_folder()
    {
        var workspace = NewRepository();

        var result = workspace.Update("Kerdos", "/home/luis/kerdos-docs", null, WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now);

        Assert.False(result.IsError);
        Assert.Equal(WorkspaceKind.Folder, workspace.Kind);
        Assert.Null(workspace.BaseBranch);
    }

    [Fact]
    public void Failed_update_leaves_the_aggregate_untouched()
    {
        var workspace = NewFolder();

        var result = workspace.Update("", "relativo", null, WorkspaceKind.Folder, null, LocalChangesPolicy.IsolatedCopy, Now.AddDays(1));

        Assert.True(result.IsError);
        Assert.Equal("Planilhas", workspace.Name);
        Assert.Equal("/home/luis/planilhas", workspace.Path);
        Assert.Equal(Now, workspace.UpdatedAtUtc);
    }
}
