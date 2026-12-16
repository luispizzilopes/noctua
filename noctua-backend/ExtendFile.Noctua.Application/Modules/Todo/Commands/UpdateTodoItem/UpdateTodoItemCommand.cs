using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.UpdateTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.UpdateTodoItem;

public record UpdateTodoItemCommand(Guid TodoListId, Guid ItemId, UpdateTodoItemRequest Request) : IRequest<ErrorOr<TodoItemResponse>>;
