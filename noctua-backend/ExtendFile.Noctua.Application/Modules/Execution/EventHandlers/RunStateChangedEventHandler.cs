using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>
/// Toda mudança de estado de uma execução: tira da fila em memória o que deixou de estar Na fila (cancelada, por exemplo)
/// e avisa a interface do novo estado e da contagem de execuções rodando e na fila.
/// </summary>
public class RunStateChangedEventHandler : INotificationHandler<RunStateChanged>
{
    private readonly IRunQueue _queue;
    private readonly IRealtimeNotifier _realtime;
    private readonly QueueStatusProvider _queueStatus;

    public RunStateChangedEventHandler(IRunQueue queue, IRealtimeNotifier realtime, QueueStatusProvider queueStatus)
    {
        _queue = queue;
        _realtime = realtime;
        _queueStatus = queueStatus;
    }

    public async Task Handle(RunStateChanged notification, CancellationToken cancellationToken)
    {
        if (notification.To != RunState.Queued)
            _queue.Remove(notification.RunId);

        await _realtime.PublishAsync(
            RealtimeEvents.RunStateChanged,
            new
            {
                notification.RunId,
                notification.AutomationId,
                From = notification.From?.ToString(),
                To = notification.To.ToString()
            },
            cancellationToken);

        await _realtime.PublishAsync(RealtimeEvents.QueueStatusChanged, await _queueStatus.GetAsync(cancellationToken), cancellationToken);
    }
}
