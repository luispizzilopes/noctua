using ErrorOr;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Operações de git de uma execução: cópia de trabalho isolada, commits e envio. Sempre o <c>git</c> instalado.</summary>
public interface IWorktreeManager
{
    /// <summary>Há alterações não salvas (arquivos modificados ou novos) na cópia de trabalho do usuário?</summary>
    Task<ErrorOr<bool>> HasLocalChangesAsync(string repositoryPath, CancellationToken cancellationToken = default);

    Task<bool> BranchExistsAsync(string repositoryPath, string branch, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria a worktree em <paramref name="worktreePath"/>. Com <paramref name="createBranch"/>, a partir da branch base
    /// (<paramref name="baseBranch"/>); sem, usa a branch já existente da execução.
    /// </summary>
    Task<ErrorOr<Success>> AddWorktreeAsync(
        string repositoryPath, string worktreePath, string branch, string baseBranch, bool createBranch,
        CancellationToken cancellationToken = default);

    /// <summary>Guarda o que ficou sem commit na branch da execução e remove a worktree; a branch permanece.</summary>
    Task<ErrorOr<Success>> RemoveWorktreeAsync(
        string repositoryPath, string worktreePath, string branch, string commitMessage, CancellationToken cancellationToken = default);

    /// <summary>Esquece as cópias de trabalho cuja pasta não existe mais (<c>git worktree prune</c>).</summary>
    Task PruneAsync(string repositoryPath, CancellationToken cancellationToken = default);

    /// <summary>Arquivos que a branch alterou em relação à base (committados).</summary>
    Task<IReadOnlyList<string>> ChangedFilesAsync(string repositoryPath, string baseBranch, string branch, CancellationToken cancellationToken = default);

    Task<int> CommitsAheadAsync(string repositoryPath, string baseBranch, string branch, CancellationToken cancellationToken = default);

    /// <summary>Envia só a branch da execução. Recusa a branch base.</summary>
    Task<ErrorOr<Success>> PushAsync(string repositoryPath, string baseBranch, string branch, CancellationToken cancellationToken = default);
}

/// <summary>Abre o PR da branch da execução para a base, sem merge (RN-P08).</summary>
public interface IPullRequestService
{
    /// <returns>O link do PR.</returns>
    Task<ErrorOr<string>> CreateAsync(
        string repositoryPath, string baseBranch, string branch, string title, string body, CancellationToken cancellationToken = default);
}
