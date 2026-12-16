using System.Text.Json.Nodes;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Recolhe o que a etapa produziu (arquivos, links, branch) e, com a permissão de envio, é o Noctua quem envia a branch
/// e abre o PR: nunca para a branch base e sem merge (RN-P06, RN-P08). O Claude Code não recebe essa permissão.
/// </summary>
public sealed class CollectArtifactsStep : IStepPipelineStep
{
    private readonly IRunScratch _scratch;
    private readonly IWorktreeManager _git;
    private readonly IPullRequestService _pullRequests;

    public CollectArtifactsStep(IRunScratch scratch, IWorktreeManager git, IPullRequestService pullRequests)
    {
        _scratch = scratch;
        _git = git;
        _pullRequests = pullRequests;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var result = context.Result!;
        var files = new List<string>();

        if (context.Branch is not null && context.RepositoryPath is not null)
        {
            // Guarda o que ficou sem commit na branch antes de olhar o que ela mudou.
            await _git.RemoveWorktreeAsync(
                context.RepositoryPath, context.WorktreePath!, context.Branch,
                $"Noctua: alterações da etapa {context.Request.Step.Key}", cancellationToken);
            files.AddRange(await _git.ChangedFilesAsync(context.RepositoryPath, context.BaseBranch!, context.Branch, cancellationToken));
        }
        else if (context.UsesTemporaryFolder)
        {
            foreach (var file in context.TouchedFiles.Concat(result.Files).Distinct())
            {
                try
                {
                    files.Add(_scratch.CopyToArtifacts(context.Request.RunId, context.WorkingDirectory, file));
                }
                catch (FileNotFoundException)
                {
                    context.Log.Add("artifact-missing", new { file });
                }
            }
        }
        else
        {
            files.AddRange(context.TouchedFiles);
        }

        string? pullRequest = null;
        if (context.Branch is not null && context.Permissions.PushCode)
        {
            var failure = await PublishAsync(context, cancellationToken);
            if (failure.Error is not null)
                return StepFailures.Configuration(context, failure.Error);
            pullRequest = failure.Url;
        }

        context.Artifacts = new StepArtifacts(
            files.Distinct().Order().ToList(), result.Links, context.Branch, pullRequest);
        context.Log.Add("artifacts", context.Artifacts);
        return null;
    }

    private async Task<(string? Url, string? Error)> PublishAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var repository = context.RepositoryPath!;
        var branch = context.Branch!;
        var baseBranch = context.BaseBranch!;

        if (await _git.CommitsAheadAsync(repository, baseBranch, branch, cancellationToken) == 0)
            return (null, null);

        var pushed = await _git.PushAsync(repository, baseBranch, branch, cancellationToken);
        if (pushed.IsError)
            return (null, $"Não foi possível enviar a branch {branch}: {pushed.FirstError.Description} O trabalho continua na branch local.");

        var request = context.Request;
        var created = await _pullRequests.CreateAsync(
            repository, baseBranch, branch, $"[Noctua] {request.AutomationName}: {request.Step.Name}",
            context.Masker.Mask(context.Result!.Summary), cancellationToken);
        return created.IsError
            ? (null, $"A branch {branch} foi enviada, mas o PR não abriu: {created.FirstError.Description}")
            : (created.Value, null);
    }
}
