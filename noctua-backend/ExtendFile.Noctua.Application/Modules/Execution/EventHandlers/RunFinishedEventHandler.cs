using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>
/// Suspensão por falhas seguidas (RN-E07): quando uma execução termina em Falhou e as últimas N execuções relevantes da
/// automação são todas Falhou, a automação passa a "Suspensa por erro". Qualquer execução concluída zera a contagem; teste,
/// Rejeitada, Cancelada, Expirada e Pulada não contam. A contagem é uma consulta, sem contador guardado que possa divergir.
/// </summary>
public class RunFinishedEventHandler : INotificationHandler<RunFinished>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RunFinishedEventHandler(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task Handle(RunFinished notification, CancellationToken cancellationToken)
    {
        if (notification.IsTest || notification.State != RunState.Failed)
            return;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var limit = settings.Limits.FailuresToSuspend;

        var recent = await _unitOfWork.RunRepository.GetRecentOutcomesAsync(notification.AutomationId, limit, cancellationToken);
        if (recent.Count < limit || recent.Any(state => state != RunState.Failed))
            return;

        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(notification.AutomationId, cancellationToken);
        if (automation is null || automation.SuspendForFailures(limit, _clock.UtcNow).IsError)
            return;

        await _unitOfWork.CommitAsync(cancellationToken);
    }
}
