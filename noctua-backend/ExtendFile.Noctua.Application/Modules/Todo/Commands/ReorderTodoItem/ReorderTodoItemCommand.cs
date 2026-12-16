using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.ReorderTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.ReorderTodoItem;

public record ReorderTodoItemCommand(Guid TodoListId, Guid ItemId, ReorderTodoItemRequest Request) : IRequest<ErrorOr<TodoItemResponse>>;
