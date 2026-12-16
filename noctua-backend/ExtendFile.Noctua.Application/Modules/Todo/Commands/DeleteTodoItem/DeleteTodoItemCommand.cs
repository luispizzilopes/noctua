using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.DeleteTodoItem;

public record DeleteTodoItemCommand(Guid TodoListId, Guid ItemId) : IRequest<ErrorOr<Deleted>>;
