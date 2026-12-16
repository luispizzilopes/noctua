using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.Responses;

public record TodoListResponse(Guid Id, string Name, DateTime CreatedAtUtc, DateTime UpdatedAtUtc)
{
    public static TodoListResponse From(TodoListAggregate list) => new(list.Id, list.Name, list.CreatedAtUtc, list.UpdatedAtUtc);
}
