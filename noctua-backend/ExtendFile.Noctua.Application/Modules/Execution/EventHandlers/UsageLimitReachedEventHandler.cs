using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>Limite de uso atingido: avisa a interface de que a fila está pausada até a liberação (RN-L04).</summary>
public class UsageLimitReachedEventHandler : INotificationHandler<UsageLimitReached>
{
    private readonly IRealtimeNotifier _realtime;

    public UsageLimitReachedEventHandler(IRealtimeNotifier realtime)
    {
        _realtime = realtime;
    }

    public Task Handle(UsageLimitReached notification, CancellationToken cancellationToken)
        => _realtime.PublishAsync(
            RealtimeEvents.UsageLimitReached,
            new { notification.RunId, notification.AutomationId, notification.ReleaseAtUtc },
            cancellationToken);
}
