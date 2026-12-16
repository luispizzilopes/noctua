using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.DeleteTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.DeleteTodoItem;

public class DeleteTodoItemCommandHandler : IRequestHandler<DeleteTodoItemCommand, ErrorOr<Deleted>>
{
    private readonly DeleteTodoItemUseCase _useCase;

    public DeleteTodoItemCommandHandler(DeleteTodoItemUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteTodoItemCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.TodoListId, command.ItemId, cancellationToken);
}
