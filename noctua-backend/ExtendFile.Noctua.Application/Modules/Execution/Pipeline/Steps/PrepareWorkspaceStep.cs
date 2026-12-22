using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Define onde o Claude trabalha: pasta temporária da execução (RN-P03), a pasta do espaço de trabalho ou, em repositório
/// que a etapa escreve, uma cópia isolada na branch da execução (RN-P06, RN-P07). A cópia do usuário nunca muda.
/// </summary>
public sealed class PrepareWorkspaceStep : IStepPipelineStep
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRunScratch _scratch;
    private readonly IWorktreeManager _git;

    public PrepareWorkspaceStep(IUnitOfWork unitOfWork, IRunScratch scratch, IWorktreeManager git)
    {
        _unitOfWork = unitOfWork;
        _scratch = scratch;
        _git = git;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var request = context.Request;

        if (request.Step.WorkspaceId is not { } workspaceId)
        {
            context.WorkingDirectory = _scratch.EnsureWorkFolder(request.RunId);
            context.UsesTemporaryFolder = true;
            return null;
        }

        var workspace = await _unitOfWork.WorkspaceRepository.GetByIdAsync(workspaceId, cancellationToken);
        if (workspace is null)
            return StepFailures.Configuration(context, "O espaço de trabalho da etapa não existe mais.");
        if (!Directory.Exists(workspace.Path))
            return StepFailures.Configuration(context, $"A pasta do espaço de trabalho \"{workspace.Name}\" não foi encontrada: {workspace.Path}.");

        context.WorkingDirectory = workspace.Path;
        if (workspace.Kind != WorkspaceKind.Repository)
            return null;

        context.RepositoryPath = workspace.Path;
        context.BaseBranch = workspace.BaseBranch;

        var existing = _scratch.ReadBranch(request.RunId, request.ItemIndex, workspaceId);
        var writes = RunFlow.WritableWorkspace(request.Step) is not null;

        // Etapa só de leitura, antes de qualquer escrita da execução: lê o repositório como está, sem criar branch.
        if (existing is null && !writes)
            return null;

        if (existing is null && workspace.LocalChangesPolicy == LocalChangesPolicy.Fail)
        {
            var changes = await _git.HasLocalChangesAsync(workspace.Path, cancellationToken);
            if (changes.IsError)
                return StepFailures.Configuration(context, changes.FirstError.Description);
            if (changes.Value)
                return StepFailures.Configuration(context,
                    $"O repositório \"{workspace.Name}\" tem alterações não salvas e a política do espaço é falhar com aviso. Salve ou descarte as alterações, ou troque a política para cópia isolada.");
        }

        var branch = existing ?? await UniqueBranchAsync(context, workspace.Path, cancellationToken);
        var worktree = _scratch.WorktreePath(request.RunId, request.ItemIndex);

        var added = await _git.AddWorktreeAsync(
            workspace.Path, worktree, branch, workspace.BaseBranch!, createBranch: existing is null, cancellationToken);
        if (added.IsError)
            return StepFailures.Configuration(context, added.FirstError.Description);

        if (existing is null)
            _scratch.WriteBranch(request.RunId, request.ItemIndex, workspaceId, branch);

        context.Branch = branch;
        context.WorktreePath = worktree;
        context.WorkingDirectory = worktree;

        // Sempre removida ao fim da etapa (o que ficou sem commit vai para a branch); a branch permanece.
        context.OnCleanup(() => RemoveWorktreeAsync(context));
        context.Log.Add("workspace", new { branch, baseBranch = workspace.BaseBranch, worktree });
        return null;
    }

    public async Task RemoveWorktreeAsync(StepExecutionContext context)
    {
        if (context.WorktreePath is null || context.RepositoryPath is null || context.Branch is null)
            return;

        await _git.RemoveWorktreeAsync(
            context.RepositoryPath, context.WorktreePath, context.Branch,
            $"Noctua: alterações da etapa {context.Request.Step.Key}", CancellationToken.None);
    }

    private async Task<string> UniqueBranchAsync(StepExecutionContext context, string repositoryPath, CancellationToken cancellationToken)
    {
        var request = context.Request;
        var redoIndex = BranchNames.RedoIndex(request.Step.Key, request.ItemIndex, await ResumeChainAsync(request.RunId, cancellationToken));
        var name = BranchNames.Build(request.AutomationName, context.LocalNow, request.ItemIndex, request.Item, redoIndex);

        var candidate = name;
        for (var suffix = 2; await _git.BranchExistsAsync(repositoryPath, candidate, cancellationToken); suffix++)
            candidate = $"{name}-{suffix}";

        return candidate;
    }

    /// <summary>A execução atual e, subindo pelas retomadas, as de que ela descende (RN-E14).</summary>
    private async Task<IReadOnlyList<Run>> ResumeChainAsync(Guid runId, CancellationToken cancellationToken)
    {
        var chain = new List<Run>();
        for (Guid? id = runId; id is { } current && chain.All(r => r.Id != current); )
        {
            var run = await _unitOfWork.RunRepository.GetByIdAsync(current, cancellationToken);
            if (run is null)
                break;

            chain.Add(run);
            id = run.ResumeOrigin?.RunId;
        }

        return chain;
    }

    /// <summary>Minúsculas, sem acentos, só letras, números e hífens.</summary>
    public static string Slug(string text, int maxLength) => BranchNames.Slug(text, maxLength);
}
