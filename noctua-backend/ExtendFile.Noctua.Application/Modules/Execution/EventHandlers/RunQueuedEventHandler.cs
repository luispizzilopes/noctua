using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>A execução entrou na fila (já gravada no banco): coloca-a na fila em memória do worker.</summary>
public class RunQueuedEventHandler : INotificationHandler<RunQueued>
{
    private readonly IRunQueue _queue;

    public RunQueuedEventHandler(IRunQueue queue)
    {
        _queue = queue;
    }

    public Task Handle(RunQueued notification, CancellationToken cancellationToken)
    {
        _queue.Enqueue(new QueuedRun(
            notification.RunId, notification.AutomationId, notification.Priority, notification.ScheduledAtUtc,
            notification.CreatedAtUtc, notification.WorkspaceId));
        return Task.CompletedTask;
    }
}
