using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Infrastructure.Services.Execution;
using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Infrastructure.Services.Git;

/// <summary>
/// Cria a cópia de trabalho de uma execução com <c>git worktree</c>, sempre a partir da branch base: a pasta do usuário
/// nunca muda de branch e duas execuções no mesmo repositório não disputam o checkout (RN-P06, RN-P07).
/// </summary>
public class WorktreeManager : IWorktreeManager
{
    public static readonly TimeSpan ShortTimeout = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan PushTimeout = TimeSpan.FromMinutes(5);

    private static readonly IReadOnlyDictionary<string, string> Identity = new Dictionary<string, string>
    {
        ["GIT_AUTHOR_NAME"] = "Noctua", ["GIT_AUTHOR_EMAIL"] = "noctua@localhost",
        ["GIT_COMMITTER_NAME"] = "Noctua", ["GIT_COMMITTER_EMAIL"] = "noctua@localhost"
    };

    private readonly string _gitBinary;

    private readonly ILoggerManager? _logger;

    public WorktreeManager(string gitBinary = "git", ILoggerManager? logger = null)
    {
        _gitBinary = gitBinary;
        _logger = logger;
    }

    public async Task<ErrorOr<bool>> HasLocalChangesAsync(string repositoryPath, CancellationToken cancellationToken = default)
    {
        var status = await GitAsync(repositoryPath, ["status", "--porcelain"], ShortTimeout, cancellationToken);
        if (status.IsError)
            return status.Errors;

        return status.Value.Succeeded
            ? status.Value.StandardOutput.Length > 0
            : GitErrors.CommandFailed(status.Value.Detail);
    }

    public async Task<bool> BranchExistsAsync(string repositoryPath, string branch, CancellationToken cancellationToken = default)
    {
        var result = await GitAsync(repositoryPath, ["rev-parse", "--verify", "--quiet", $"refs/heads/{branch}"], ShortTimeout, cancellationToken);
        return !result.IsError && result.Value.Succeeded;
    }

    public async Task<ErrorOr<Success>> AddWorktreeAsync(
        string repositoryPath, string worktreePath, string branch, string baseBranch, bool createBranch,
        CancellationToken cancellationToken = default)
    {
        await DiscardLeftoverAsync(repositoryPath, worktreePath, cancellationToken);
        Directory.CreateDirectory(Path.GetDirectoryName(worktreePath)!);

        IReadOnlyList<string> arguments;
        if (createBranch)
        {
            var start = await ResolveStartPointAsync(repositoryPath, baseBranch, cancellationToken);
            if (start.IsError)
                return start.Errors;

            arguments = ["worktree", "add", "-b", branch, "--", worktreePath, start.Value];
        }
        else
        {
            arguments = ["worktree", "add", "--", worktreePath, branch];
        }

        var added = await GitAsync(repositoryPath, arguments, ShortTimeout, cancellationToken);
        if (added.IsError)
            return added.Errors;

        return added.Value.Succeeded ? Result.Success : GitErrors.CommandFailed(added.Value.Detail);
    }

    public async Task<ErrorOr<Success>> RemoveWorktreeAsync(
        string repositoryPath, string worktreePath, string branch, string commitMessage, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(worktreePath))
            return Result.Success;

        // O que o Claude deixou sem commit não pode se perder junto com a pasta: vai para a branch da execução.
        var pending = await GitAsync(worktreePath, ["status", "--porcelain"], ShortTimeout, cancellationToken);
        if (!pending.IsError && pending.Value.Succeeded && pending.Value.StandardOutput.Length > 0)
        {
            await GitAsync(worktreePath, ["add", "-A"], ShortTimeout, cancellationToken);
            var committed = await GitAsync(worktreePath, ["commit", "-m", commitMessage], ShortTimeout, cancellationToken, Identity);
            if (!committed.IsError && !committed.Value.Succeeded)
                return GitErrors.CommandFailed(committed.Value.Detail);
        }

        await DiscardLeftoverAsync(repositoryPath, worktreePath, cancellationToken);
        return Result.Success;
    }

    public async Task PruneAsync(string repositoryPath, CancellationToken cancellationToken = default)
    {
        if (Directory.Exists(repositoryPath))
            await GitAsync(repositoryPath, ["worktree", "prune"], ShortTimeout, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ChangedFilesAsync(
        string repositoryPath, string baseBranch, string branch, CancellationToken cancellationToken = default)
    {
        var start = await ResolveStartPointAsync(repositoryPath, baseBranch, cancellationToken);
        if (start.IsError)
            return [];

        var diff = await GitAsync(repositoryPath, ["diff", "--name-only", $"{start.Value}...{branch}"], ShortTimeout, cancellationToken);
        return diff.IsError || !diff.Value.Succeeded
            ? []
            : diff.Value.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    public async Task<int> CommitsAheadAsync(
        string repositoryPath, string baseBranch, string branch, CancellationToken cancellationToken = default)
    {
        var start = await ResolveStartPointAsync(repositoryPath, baseBranch, cancellationToken);
        if (start.IsError)
            return 0;

        var count = await GitAsync(repositoryPath, ["rev-list", "--count", $"{start.Value}..{branch}"], ShortTimeout, cancellationToken);
        return !count.IsError && count.Value.Succeeded && int.TryParse(count.Value.StandardOutput, out var ahead) ? ahead : 0;
    }

    public async Task<ErrorOr<Success>> PushAsync(
        string repositoryPath, string baseBranch, string branch, CancellationToken cancellationToken = default)
    {
        // Proteção da branch base (RN-P08): nenhum caminho do Noctua envia para ela.
        if (string.Equals(branch, baseBranch, StringComparison.Ordinal) || branch.Length == 0 || branch.StartsWith('-'))
            return Error.Validation("Git.PushBaseBranch", "O Noctua nunca envia código para a branch base.");

        var pushed = await GitAsync(
            repositoryPath, ["push", "--set-upstream", "origin", $"refs/heads/{branch}:refs/heads/{branch}"], PushTimeout, cancellationToken);
        if (pushed.IsError)
            return pushed.Errors;

        return pushed.Value.Succeeded ? Result.Success : GitErrors.CommandFailed(pushed.Value.Detail);
    }

    /// <summary>A branch base local, ou a do remoto quando só ela existe.</summary>
    private async Task<ErrorOr<string>> ResolveStartPointAsync(string repositoryPath, string baseBranch, CancellationToken cancellationToken)
    {
        foreach (var candidate in new[] { $"refs/heads/{baseBranch}", $"refs/remotes/origin/{baseBranch}" })
        {
            var check = await GitAsync(repositoryPath, ["rev-parse", "--verify", "--quiet", candidate], ShortTimeout, cancellationToken);
            if (!check.IsError && check.Value.Succeeded)
                return candidate;
        }

        return GitErrors.CommandFailed($"a branch base \"{baseBranch}\" não existe no repositório.");
    }

    private async Task DiscardLeftoverAsync(string repositoryPath, string worktreePath, CancellationToken cancellationToken)
    {
        await GitAsync(repositoryPath, ["worktree", "remove", "--force", "--", worktreePath], ShortTimeout, cancellationToken);
        if (RobustDirectory.TryDelete(worktreePath) is { } problem)
            _logger?.LogWarn(problem, "Não foi possível remover completamente a worktree {Worktree}.", worktreePath);
        await GitAsync(repositoryPath, ["worktree", "prune"], ShortTimeout, cancellationToken);
    }

    private Task<ErrorOr<GitResult>> GitAsync(
        string directory, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? environment = null)
        => GitProcess.RunAsync(_gitBinary, directory, arguments, timeout, cancellationToken, environment);
}
