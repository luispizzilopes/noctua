using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.AddTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.AddTodoItem;

public record AddTodoItemCommand(Guid TodoListId, AddTodoItemRequest Request) : IRequest<ErrorOr<TodoItemResponse>>;
