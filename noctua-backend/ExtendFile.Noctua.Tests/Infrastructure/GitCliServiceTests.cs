using ExtendFile.Noctua.Infrastructure.Services.Git;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Usa o git de verdade em repositórios temporários.</summary>
public class GitCliServiceTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly GitCliService _git = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Plain_folder_is_not_a_repository_and_git_is_not_even_started()
    {
        var folder = _temp.Combine("planilhas");
        Directory.CreateDirectory(folder);
        var withoutGit = new GitCliService("git-que-nao-existe");

        var result = await withoutGit.InspectAsync(folder);

        Assert.False(result.IsError);
        Assert.False(result.Value.IsRepository);
        Assert.Null(result.Value.DefaultBranch);
        Assert.Empty(result.Value.Branches);
    }

    [Fact]
    public async Task Repository_reports_default_branch_and_every_local_branch()
    {
        var repo = GitTestHelper.InitRepository(_temp.Combine("kerdos"));
        GitTestHelper.Run(repo, "branch", "feature/exportar-pdf");
        GitTestHelper.Run(repo, "branch", "release");

        var result = await _git.InspectAsync(repo);

        Assert.False(result.IsError);
        Assert.True(result.Value.IsRepository);
        Assert.Equal("main", result.Value.DefaultBranch);
        Assert.Equal(["feature/exportar-pdf", "main", "release"], result.Value.Branches);
    }

    [Fact]
    public async Task Repository_without_commits_has_a_default_branch_name_but_no_branches()
    {
        var repo = GitTestHelper.InitRepository(_temp.Combine("vazio"), branch: "trunk", commit: false);

        var result = await _git.InspectAsync(repo);

        Assert.True(result.Value.IsRepository);
        Assert.Equal("trunk", result.Value.DefaultBranch);
        Assert.Empty(result.Value.Branches);
    }

    [Fact]
    public async Task Default_branch_comes_from_the_remote_and_remote_only_branches_are_listed_once()
    {
        var origin = _temp.Combine("origin.git");
        var source = GitTestHelper.InitRepository(_temp.Combine("fonte"));
        GitTestHelper.Run(source, "branch", "develop");
        Directory.CreateDirectory(origin);
        GitTestHelper.Run(origin, "init", "--bare", "-b", "develop");
        GitTestHelper.Run(source, "push", origin, "main", "develop");
        var clone = _temp.Combine("clone");
        GitTestHelper.Run(_temp.Path, "clone", origin, clone);
        GitTestHelper.Run(clone, "checkout", "-b", "trabalho-local");

        var result = await _git.InspectAsync(clone);

        Assert.True(result.Value.IsRepository);
        // O padrão é o do remoto (develop), não a branch em que o usuário está (trabalho-local).
        Assert.Equal("develop", result.Value.DefaultBranch);
        Assert.Equal(["develop", "main", "trabalho-local"], result.Value.Branches);
        Assert.DoesNotContain("HEAD", result.Value.Branches);
    }

    [Fact]
    public async Task Detached_head_without_remote_has_no_default_branch()
    {
        var repo = GitTestHelper.InitRepository(_temp.Combine("solto"));
        GitTestHelper.Run(repo, "checkout", "--detach");

        var result = await _git.InspectAsync(repo);

        Assert.True(result.Value.IsRepository);
        Assert.Null(result.Value.DefaultBranch);
        Assert.Equal(["main"], result.Value.Branches);
    }

    [Fact]
    public async Task Subfolder_of_a_repository_is_not_itself_a_repository()
    {
        var repo = GitTestHelper.InitRepository(_temp.Combine("mono"));
        var sub = Path.Combine(repo, "pacote");
        Directory.CreateDirectory(sub);

        var result = await _git.InspectAsync(sub);

        Assert.False(result.Value.IsRepository);
    }

    [Fact]
    public async Task Linked_worktree_whose_dot_git_is_a_file_is_a_repository()
    {
        var repo = GitTestHelper.InitRepository(_temp.Combine("principal"));
        var worktree = _temp.Combine("arvore");
        GitTestHelper.Run(repo, "worktree", "add", worktree, "-b", "ramo-da-arvore");

        var result = await _git.InspectAsync(worktree);

        Assert.True(result.Value.IsRepository);
        Assert.Equal("ramo-da-arvore", result.Value.DefaultBranch);
    }

    [Fact]
    public async Task Broken_dot_git_returns_a_git_error_in_portuguese()
    {
        var folder = _temp.Combine("quebrado");
        Directory.CreateDirectory(Path.Combine(folder, ".git"));

        var result = await _git.InspectAsync(folder);

        var error = Assert.Single(result.Errors);
        Assert.Equal("Git.CommandFailed", error.Code);
        Assert.StartsWith("Não foi possível ler o repositório git", error.Description);
    }

    [Fact]
    public async Task Missing_git_binary_is_reported_when_the_folder_needs_it()
    {
        var repo = GitTestHelper.InitRepository(_temp.Combine("kerdos"));
        var withoutGit = new GitCliService("git-que-nao-existe");

        var result = await withoutGit.InspectAsync(repo);

        Assert.Equal("Git.NotInstalled", Assert.Single(result.Errors).Code);
    }

    [Fact]
    public async Task Cancellation_is_propagated()
    {
        var repo = GitTestHelper.InitRepository(_temp.Combine("kerdos"));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _git.InspectAsync(repo, cts.Token));
    }
}
