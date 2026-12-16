using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.ToggleTodoItem;

public record ToggleTodoItemCommand(Guid TodoListId, Guid ItemId) : IRequest<ErrorOr<TodoItemResponse>>;
