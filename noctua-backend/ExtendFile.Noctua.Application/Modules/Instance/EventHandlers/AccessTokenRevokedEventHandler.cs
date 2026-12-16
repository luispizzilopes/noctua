using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Modules.Instance.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.EventHandlers;

/// <summary>Token revogado: quem estava conectado ao hub com ele precisa reconectar com o novo.</summary>
public class AccessTokenRevokedEventHandler : INotificationHandler<AccessTokenRevoked>
{
    private readonly IRealtimeNotifier _realtimeNotifier;

    public AccessTokenRevokedEventHandler(IRealtimeNotifier realtimeNotifier)
    {
        _realtimeNotifier = realtimeNotifier;
    }

    public Task Handle(AccessTokenRevoked notification, CancellationToken cancellationToken)
        => _realtimeNotifier.DisconnectAllAsync(cancellationToken);
}
