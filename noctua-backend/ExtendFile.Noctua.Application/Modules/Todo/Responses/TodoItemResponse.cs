using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Todo.Enums;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.Responses;

public record TodoItemResponse(
    Guid Id,
    Guid TodoListId,
    double Position,
    string Title,
    string? Summary,
    TaskRunState? RunState,
    IReadOnlyList<string> Labels,
    DateTime? Date,
    IReadOnlyList<TaskArtifact> Artifacts,
    Guid? RunId,
    Guid? AutomationId,
    TodoItemStatus Status,
    DateTime? CompletedAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<TaskRecurrence> Recurrences)
{
    public static TodoItemResponse From(TodoItemAggregate item) => new(
        item.Id,
        item.TodoListId,
        item.Position,
        item.Content.Title,
        item.Content.Summary,
        item.Content.RunState,
        item.Content.Labels,
        item.Content.DateUtc,
        item.Content.Artifacts,
        item.Content.RunId,
        item.Content.AutomationId,
        item.Status,
        item.CompletedAtUtc,
        item.CreatedAtUtc,
        item.UpdatedAtUtc,
        item.Content.Recurrences);
}
