using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Delivery;

/// <summary>
/// Liga os eventos do motor à entrega de tarefas (RN-E03). Roda depois do commit da execução e nunca a derruba: qualquer
/// falha aqui só é registrada, e o reprocessamento na partida entrega o que faltou.
/// </summary>
public class TaskDeliveryEventHandler :
    INotificationHandler<RunQueued>,
    INotificationHandler<StepCompleted>,
    INotificationHandler<ApprovalRequested>,
    INotificationHandler<ApprovalResolved>,
    INotificationHandler<ActionBlocked>,
    INotificationHandler<RunFinished>
{
    private readonly TaskDeliveryService _delivery;
    private readonly ILoggerManager _logger;

    public TaskDeliveryEventHandler(TaskDeliveryService delivery, ILoggerManager logger)
    {
        _delivery = delivery;
        _logger = logger.ForContext<TaskDeliveryEventHandler>();
    }

    public Task Handle(RunQueued notification, CancellationToken cancellationToken)
        => SyncAsync(notification.RunId, new DeliveryTrigger(DeliveryTriggerKind.Queued), cancellationToken);

    public Task Handle(StepCompleted notification, CancellationToken cancellationToken)
        => SyncAsync(notification.RunId, new DeliveryTrigger(DeliveryTriggerKind.StepCompleted, notification.StepKey), cancellationToken);

    public Task Handle(ApprovalRequested notification, CancellationToken cancellationToken)
        => SyncAsync(notification.RunId, new DeliveryTrigger(DeliveryTriggerKind.ApprovalRequested, notification.StepKey), cancellationToken);

    public Task Handle(ApprovalResolved notification, CancellationToken cancellationToken)
        => SyncAsync(notification.RunId, new DeliveryTrigger(DeliveryTriggerKind.ApprovalResolved), cancellationToken);

    public Task Handle(ActionBlocked notification, CancellationToken cancellationToken)
        => SyncAsync(notification.RunId, new DeliveryTrigger(DeliveryTriggerKind.ActionBlocked, notification.StepKey), cancellationToken);

    public Task Handle(RunFinished notification, CancellationToken cancellationToken)
        => SyncAsync(notification.RunId, new DeliveryTrigger(DeliveryTriggerKind.Finished), cancellationToken);

    private async Task SyncAsync(Guid runId, DeliveryTrigger trigger, CancellationToken cancellationToken)
    {
        try
        {
            await _delivery.SyncAsync(runId, trigger, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Falha ao entregar a tarefa da execução {Run} ({Gatilho}).", runId, trigger.Kind);
        }
    }
}
