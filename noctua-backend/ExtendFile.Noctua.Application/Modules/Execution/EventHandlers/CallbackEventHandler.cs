using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>
/// Avisa a interface do que acontece com a espera de um callback, depois do commit (RN-H32, RN-H38, RN-H43): a tela da execução
/// atualiza sem recarregar. Nenhum evento leva o token nem o conteúdo recebido (RN-H44).
/// </summary>
public class CallbackEventHandler :
    INotificationHandler<CallbackWaiting>,
    INotificationHandler<CallbackReceived>,
    INotificationHandler<CallbackExpired>,
    INotificationHandler<CallbackExtended>
{
    private readonly IRealtimeNotifier _realtime;

    public CallbackEventHandler(IRealtimeNotifier realtime)
    {
        _realtime = realtime;
    }

    public Task Handle(CallbackWaiting e, CancellationToken cancellationToken)
        => _realtime.PublishAsync(RealtimeEvents.CallbackWaiting,
            new { e.RunId, e.AutomationId, e.StepKey, e.StepRunId, e.ExpiresAtUtc }, cancellationToken);

    public Task Handle(CallbackReceived e, CancellationToken cancellationToken)
        => _realtime.PublishAsync(RealtimeEvents.CallbackReceived,
            new { e.RunId, e.AutomationId, e.StepKey, e.StepRunId, e.Manual }, cancellationToken);

    public Task Handle(CallbackExpired e, CancellationToken cancellationToken)
        => _realtime.PublishAsync(RealtimeEvents.CallbackExpired,
            new { e.RunId, e.AutomationId, e.StepKey, e.Followed }, cancellationToken);

    public Task Handle(CallbackExtended e, CancellationToken cancellationToken)
        => _realtime.PublishAsync(RealtimeEvents.CallbackExtended,
            new { e.RunId, e.AutomationId, e.StepKey, e.ExpiresAtUtc }, cancellationToken);
}
