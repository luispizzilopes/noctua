using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Notification.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.DataRetention;

/// <summary>
/// Limpeza de dados antigos (RN-E11, RN-N05): logs completos, artefatos e sobras de execuções finalizadas há mais que a retenção;
/// sobras de pastas temporárias e cópias de trabalho sem execução em andamento; notificações antigas que não são pendências abertas.
/// Nunca toca em execução que não terminou, qualquer que seja a idade. Enviado de hora em hora pelo <c>RetentionCleanupJob</c>.
/// </summary>
public record CleanupRetentionCommand : IRequest<ErrorOr<CleanupRetentionResult>>;

public record CleanupRetentionResult(int RunsPurged, int LeftoversRemoved, int NotificationsDeleted);

public class CleanupRetentionCommandHandler : IRequestHandler<CleanupRetentionCommand, ErrorOr<CleanupRetentionResult>>
{
    /// <summary>Execuções por lote: cada lote é gravado antes do próximo, então uma queda no meio retoma de onde parou.</summary>
    public const int BatchSize = 200;
    private const int MaxBatchesPerRound = 25;
    private const int NotificationBatchSize = 500;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IRunLogStore _logs;
    private readonly IRunScratch _scratch;
    private readonly IWorktreeManager _git;
    private readonly ILoggerManager _logger;

    public CleanupRetentionCommandHandler(
        IUnitOfWork unitOfWork, IClock clock, IRunLogStore logs, IRunScratch scratch, IWorktreeManager git, ILoggerManager logger)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logs = logs;
        _scratch = scratch;
        _git = git;
        _logger = logger.ForContext<CleanupRetentionCommandHandler>();
    }

    public async Task<ErrorOr<CleanupRetentionResult>> Handle(CleanupRetentionCommand command, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var retention = (await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken)).Retention;

        var purged = await PurgeRunsAsync(now.AddDays(-retention.LogDays), now, cancellationToken);
        var leftovers = await RemoveLeftoversAsync(cancellationToken);
        var notifications = await DeleteNotificationsAsync(now.AddDays(-retention.NotificationDays), cancellationToken);

        return new CleanupRetentionResult(purged, leftovers, notifications);
    }

    // ---------- logs e artefatos (RN-E11)

    private async Task<int> PurgeRunsAsync(DateTime cutoff, DateTime now, CancellationToken cancellationToken)
    {
        var total = 0;
        for (var batch = 0; batch < MaxBatchesPerRound; batch++)
        {
            var runs = await _unitOfWork.RunRepository.ListPurgeableAsync(cutoff, BatchSize, cancellationToken);
            if (runs.Count == 0)
                break;

            foreach (var run in runs)
            {
                // Os arquivos saem antes da marca: se cair no meio, a próxima rodada refaz esta execução.
                await _logs.DeleteAsync(run.Id, cancellationToken);
                _scratch.PurgeArtifacts(run.Id);
                _scratch.Cleanup(run.Id);
                run.MarkLogPurged(now);
            }

            await _unitOfWork.CommitAsync(cancellationToken);
            total += runs.Count;

            if (runs.Count < BatchSize)
                break;
        }

        return total;
    }

    // ---------- sobras de tmp/ e worktrees/

    /// <summary>Pastas de execuções que já terminaram (ou que nem existem mais): quem está em andamento nunca é tocado.</summary>
    private async Task<int> RemoveLeftoversAsync(CancellationToken cancellationToken)
    {
        var folders = _scratch.ListLeftoverFolders();
        if (folders.Count == 0)
            return 0;

        var running = await _unitOfWork.RunRepository.GetNonFinalIdsAsync(folders.Select(f => f.RunId).Distinct().ToList(), cancellationToken);
        var removable = folders.Where(f => !running.Contains(f.RunId)).ToList();
        foreach (var folder in removable)
            _scratch.DeleteFolder(folder.Path);

        if (removable.Count > 0)
            await PruneRepositoriesAsync(cancellationToken);

        return removable.Count;
    }

    /// <summary>Com as pastas das cópias de trabalho apagadas, o git ainda guarda o registro delas: <c>git worktree prune</c> em cada repositório.</summary>
    private async Task PruneRepositoriesAsync(CancellationToken cancellationToken)
    {
        var page = await _unitOfWork.WorkspaceRepository.ListAsync(new PaginationParams { Page = 1, PageSize = PaginationParams.MaxPageSize }, cancellationToken);
        foreach (var workspace in page.Items.Where(w => w.Kind == WorkspaceKind.Repository))
        {
            try
            {
                await _git.PruneAsync(workspace.Path, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Falha ao limpar as cópias de trabalho de {Repositorio}.", workspace.Name);
            }
        }
    }

    // ---------- notificações (RN-N05)

    private async Task<int> DeleteNotificationsAsync(DateTime cutoff, CancellationToken cancellationToken)
    {
        // Acionável não resolvida fica enquanto a pendência existir.
        var actionable = NotificationCatalog.All.Where(t => t.Actions.Count > 0).Select(t => t.Type).ToList();

        var total = 0;
        for (var batch = 0; batch < MaxBatchesPerRound; batch++)
        {
            var expired = await _unitOfWork.NotificationRepository.ListExpiredAsync(cutoff, actionable, NotificationBatchSize, cancellationToken);
            if (expired.Count == 0)
                break;

            foreach (var notification in expired)
                _unitOfWork.NotificationRepository.Remove(notification);

            await _unitOfWork.CommitAsync(cancellationToken);
            total += expired.Count;

            if (expired.Count < NotificationBatchSize)
                break;
        }

        return total;
    }
}
