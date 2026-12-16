using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Queries.GetTodoList;

public record GetTodoListQuery(Guid Id) : IRequest<ErrorOr<TodoListResponse>>;
