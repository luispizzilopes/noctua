using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Modules.Board.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.EventHandlers;

/// <summary>
/// Cartão criado, alterado, movido, arquivado ou removido: avisa a interface aberta, qualquer que seja a origem.
/// O aviso só diz o que mudou; a tela busca o cartão pela API.
/// </summary>
public class CardChangedEventHandler : INotificationHandler<CardChanged>
{
    private readonly IRealtimeNotifier _realtimeNotifier;

    public CardChangedEventHandler(IRealtimeNotifier realtimeNotifier)
    {
        _realtimeNotifier = realtimeNotifier;
    }

    public Task Handle(CardChanged notification, CancellationToken cancellationToken)
        => _realtimeNotifier.PublishAsync(
            RealtimeEvents.CardChanged,
            new { notification.CardId, notification.BoardId, Change = notification.Change.ToString() },
            cancellationToken);
}
