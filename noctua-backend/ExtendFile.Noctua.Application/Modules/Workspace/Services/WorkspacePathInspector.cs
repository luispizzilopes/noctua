using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using ExtendFile.Noctua.Domain.Modules.Workspace.Services;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Services;

public record InspectedWorkspacePath(string CanonicalPath, GitInspection Git);

public record WorkspaceKindResolution(WorkspaceKind Kind, string? BaseBranch);

/// <summary>
/// Tudo o que se confere sobre uma pasta antes de ela virar espaço de trabalho: caminho absoluto,
/// pasta sensível (RN-P02, antes e depois de resolver links), existência e leitura do git.
/// Compartilhado por cadastro e edição para que as duas regras nunca divirjam.
/// </summary>
public class WorkspacePathInspector
{
    private readonly IPathResolver _pathResolver;
    private readonly SensitivePathPolicy _sensitivePaths;
    private readonly IGitService _git;

    public WorkspacePathInspector(IPathResolver pathResolver, SensitivePathPolicy sensitivePaths, IGitService git)
    {
        _pathResolver = pathResolver;
        _sensitivePaths = sensitivePaths;
        _git = git;
    }

    public async Task<ErrorOr<InspectedWorkspacePath>> InspectAsync(string? rawPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawPath) || !Path.IsPathRooted(rawPath.Trim()))
            return WorkspaceErrors.PathNotAbsolute;

        var resolved = _pathResolver.Resolve(rawPath.Trim());

        // Primeiro o caminho como foi digitado: assim "~/.ssh" é "sensível" mesmo que não exista,
        // e a resposta não revela se a pasta existe.
        var typed = _sensitivePaths.Check(resolved.FullPath);
        if (typed.IsError)
            return typed.Errors;

        if (!resolved.Exists)
            return WorkspaceErrors.PathMissing(resolved.FullPath);
        if (!resolved.IsDirectory)
            return WorkspaceErrors.PathNotDirectory;

        // Depois o destino real: um atalho comum pode apontar para uma pasta sensível.
        var target = _sensitivePaths.Check(resolved.CanonicalPath);
        if (target.IsError)
            return target.Errors;

        var git = await _git.InspectAsync(resolved.CanonicalPath, cancellationToken);
        if (git.IsError)
            return git.Errors;

        return new InspectedWorkspacePath(resolved.CanonicalPath, git.Value);
    }

    /// <summary>Define o tipo (pasta ou repositório) e valida a branch base contra as branches que existem.</summary>
    public static ErrorOr<WorkspaceKindResolution> ResolveKind(GitInspection git, string? requestedBranch)
    {
        var requested = string.IsNullOrWhiteSpace(requestedBranch) ? null : requestedBranch.Trim();

        if (!git.IsRepository)
        {
            return requested is null
                ? new WorkspaceKindResolution(WorkspaceKind.Folder, null)
                : WorkspaceErrors.BaseBranchNotApplicable;
        }

        if (git.Branches.Count == 0)
            return WorkspaceErrors.RepositoryWithoutBranches;

        var branch = requested ?? git.DefaultBranch;
        if (branch is null)
            return WorkspaceErrors.BaseBranchRequired;
        if (!git.Branches.Contains(branch, StringComparer.Ordinal))
            return WorkspaceErrors.BaseBranchNotFound(branch);

        return new WorkspaceKindResolution(WorkspaceKind.Repository, branch);
    }
}
