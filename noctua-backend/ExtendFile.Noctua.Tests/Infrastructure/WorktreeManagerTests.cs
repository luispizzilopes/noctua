using ExtendFile.Noctua.Infrastructure.Services.Execution;
using ExtendFile.Noctua.Infrastructure.Services.Git;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Git de verdade em repositórios temporários (nunca mockado): worktree, branch, commits e envio.</summary>
public class WorktreeManagerTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly WorktreeManager _git = new();
    private readonly string _repo;
    private readonly string _remote;

    public WorktreeManagerTests()
    {
        (_repo, _remote) = GitTestHelper.InitRepositoryWithRemote(_temp.Combine("kerdos"), _temp.Combine("remoto.git"));
    }

    public void Dispose() => _temp.Dispose();

    private string Worktree(string name = "wt") => _temp.Combine("worktrees", name);

    [Fact]
    public async Task A_new_worktree_branches_from_the_base_and_leaves_the_users_checkout_alone()
    {
        GitTestHelper.Run(_repo, "checkout", "-b", "outra");
        File.WriteAllText(Path.Combine(_repo, "rascunho.txt"), "meu trabalho");

        var added = await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/1", "main", createBranch: true);

        Assert.False(added.IsError);
        Assert.True(File.Exists(Path.Combine(Worktree(), "README.md")));
        Assert.False(File.Exists(Path.Combine(Worktree(), "rascunho.txt")));
        Assert.Equal("outra", GitTestHelper.Run(_repo, "branch", "--show-current"));
        Assert.Equal("meu trabalho", File.ReadAllText(Path.Combine(_repo, "rascunho.txt")));
        Assert.True(await _git.BranchExistsAsync(_repo, "noctua/x/1"));
    }

    [Fact]
    public async Task Detects_local_changes_including_new_files()
    {
        Assert.False((await _git.HasLocalChangesAsync(_repo)).Value);

        File.WriteAllText(Path.Combine(_repo, "novo.txt"), "x");
        Assert.True((await _git.HasLocalChangesAsync(_repo)).Value);

        GitTestHelper.Run(_repo, "add", "-A");
        GitTestHelper.Run(_repo, "commit", "-m", "novo");
        File.AppendAllText(Path.Combine(_repo, "README.md"), "mais");
        Assert.True((await _git.HasLocalChangesAsync(_repo)).Value);
    }

    [Fact]
    public async Task Removing_the_worktree_commits_what_was_left_loose_and_keeps_the_branch()
    {
        await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/1", "main", createBranch: true);
        File.WriteAllText(Path.Combine(Worktree(), "feito.txt"), "trabalho da etapa");

        var removed = await _git.RemoveWorktreeAsync(_repo, Worktree(), "noctua/x/1", "Noctua: etapa");

        Assert.False(removed.IsError);
        Assert.False(Directory.Exists(Worktree()));
        Assert.Equal(1, await _git.CommitsAheadAsync(_repo, "main", "noctua/x/1"));
        Assert.Equal(["feito.txt"], await _git.ChangedFilesAsync(_repo, "main", "noctua/x/1"));
        Assert.Single(GitTestHelper.Run(_repo, "worktree", "list").Split('\n'));
    }

    [Fact]
    public async Task A_later_step_resumes_on_the_same_branch_and_sees_the_earlier_work()
    {
        await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/1", "main", createBranch: true);
        File.WriteAllText(Path.Combine(Worktree(), "a.txt"), "1");
        await _git.RemoveWorktreeAsync(_repo, Worktree(), "noctua/x/1", "etapa 1");

        var again = await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/1", "main", createBranch: false);

        Assert.False(again.IsError);
        Assert.Equal("1", File.ReadAllText(Path.Combine(Worktree(), "a.txt")));
    }

    [Fact]
    public async Task A_worktree_left_behind_by_a_crash_is_replaced()
    {
        await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/1", "main", createBranch: true);
        File.WriteAllText(Path.Combine(Worktree(), "lixo.txt"), "sobra");

        var again = await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/2", "main", createBranch: true);

        Assert.False(again.IsError);
        Assert.False(File.Exists(Path.Combine(Worktree(), "lixo.txt")));
    }

    [Fact]
    public async Task A_missing_base_branch_is_an_error_not_a_crash()
    {
        var added = await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/1", "inexistente", createBranch: true);

        Assert.True(added.IsError);
        Assert.Contains("inexistente", added.FirstError.Description);
    }

    [Fact]
    public async Task Pushes_only_the_run_branch_and_never_the_base_branch()
    {
        await _git.AddWorktreeAsync(_repo, Worktree(), "noctua/x/1", "main", createBranch: true);
        File.WriteAllText(Path.Combine(Worktree(), "a.txt"), "1");
        await _git.RemoveWorktreeAsync(_repo, Worktree(), "noctua/x/1", "etapa");
        var mainBefore = GitTestHelper.Run(_remote, "rev-parse", "main");

        var refused = await _git.PushAsync(_repo, "main", "main");
        var pushed = await _git.PushAsync(_repo, "main", "noctua/x/1");

        Assert.True(refused.IsError);
        Assert.Contains("branch base", refused.FirstError.Description);
        Assert.False(pushed.IsError);
        Assert.Equal(mainBefore, GitTestHelper.Run(_remote, "rev-parse", "main"));
        Assert.Contains("refs/heads/noctua/x/1", GitTestHelper.Run(_remote, "for-each-ref", "--format=%(refname)"));
    }

    [Fact]
    public async Task The_pull_request_service_refuses_to_open_a_pr_from_the_base_branch()
    {
        if (!FakeClaude.IsSupported) return;
        var gh = FakeGh.Create(_temp);

        var refused = await new GhCliService(gh.ScriptPath).CreateAsync(_repo, "main", "main", "t", "b");
        var opened = await new GhCliService(gh.ScriptPath).CreateAsync(_repo, "main", "noctua/x/1", "Título", "Corpo");

        Assert.True(refused.IsError);
        Assert.Equal(FakeGh.PullRequestUrl, opened.Value);
        Assert.Equal(1, gh.CallCount);
        Assert.Equal("noctua/x/1", gh.Argument("--head"));
        Assert.Equal("main", gh.Argument("--base"));
        Assert.DoesNotContain("merge", gh.Arguments);
    }

    [Fact]
    public void Run_folders_are_created_per_run_and_cleanup_keeps_the_artifacts()
    {
        var paths = new NoctuaPaths(_temp.Combine("home"));
        paths.EnsureCreated();
        var scratch = new RunScratch(paths);
        var runId = Guid.NewGuid();

        var work = scratch.EnsureWorkFolder(runId);
        File.WriteAllText(Path.Combine(work, "relatorio.md"), "texto");
        var workspaceId = Guid.NewGuid();
        scratch.WriteBranch(runId, null, workspaceId, "noctua/x/1");
        scratch.CopyToArtifacts(runId, work, "relatorio.md");
        Assert.Equal("noctua/x/1", scratch.ReadBranch(runId, null, workspaceId));
        Assert.Null(scratch.ReadBranch(runId, 0, workspaceId));
        // Outro repositório na mesma execução não herda a branch (ela não existe lá).
        Assert.Null(scratch.ReadBranch(runId, null, Guid.NewGuid()));

        scratch.Cleanup(runId);

        Assert.False(Directory.Exists(work));
        Assert.Null(scratch.ReadBranch(runId, null, workspaceId));
        Assert.True(File.Exists(Path.Combine(paths.Artifacts, runId.ToString("N"), "relatorio.md")));
    }

    [Fact]
    public void Artifacts_cannot_be_copied_from_outside_the_work_folder()
    {
        var paths = new NoctuaPaths(_temp.Combine("home"));
        paths.EnsureCreated();
        var scratch = new RunScratch(paths);
        var work = scratch.EnsureWorkFolder(Guid.NewGuid());
        File.WriteAllText(_temp.Combine("segredo.txt"), "x");

        Assert.Throws<FileNotFoundException>(() => scratch.CopyToArtifacts(Guid.NewGuid(), work, "../../../segredo.txt"));
    }
}
