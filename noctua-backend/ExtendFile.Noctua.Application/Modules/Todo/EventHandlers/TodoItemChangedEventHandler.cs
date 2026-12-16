using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Modules.Todo.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.EventHandlers;

/// <summary>Item criado, alterado, concluído, reaberto, movido ou removido: avisa a interface aberta.</summary>
public class TodoItemChangedEventHandler : INotificationHandler<TodoItemChanged>
{
    private readonly IRealtimeNotifier _realtimeNotifier;

    public TodoItemChangedEventHandler(IRealtimeNotifier realtimeNotifier)
    {
        _realtimeNotifier = realtimeNotifier;
    }

    public Task Handle(TodoItemChanged notification, CancellationToken cancellationToken)
        => _realtimeNotifier.PublishAsync(
            RealtimeEvents.TodoItemChanged,
            new { notification.ItemId, notification.TodoListId, Change = notification.Change.ToString() },
            cancellationToken);
}
