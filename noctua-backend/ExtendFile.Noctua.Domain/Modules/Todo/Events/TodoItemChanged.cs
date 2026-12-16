using ExtendFile.Noctua.BuildingBlocks.Common.Interfaces.Events;

namespace ExtendFile.Noctua.Domain.Modules.Todo.Events;

public enum TodoItemChange
{
    Created = 1,
    Updated = 2,
    Completed = 3,
    Reopened = 4,
    Moved = 5,
    Deleted = 6
}

/// <summary>Item criado, alterado, concluído, reaberto, movido ou removido, por qualquer origem.</summary>
public record TodoItemChanged(Guid ItemId, Guid TodoListId, TodoItemChange Change) : IDomainEvent;
