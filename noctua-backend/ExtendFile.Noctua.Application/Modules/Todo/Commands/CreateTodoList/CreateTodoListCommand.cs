using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.CreateTodoList;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.CreateTodoList;

public record CreateTodoListCommand(CreateTodoListRequest Request) : IRequest<ErrorOr<TodoListResponse>>;
