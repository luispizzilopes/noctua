using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.DeleteTodoList;

public record DeleteTodoListCommand(Guid Id) : IRequest<ErrorOr<Deleted>>;
