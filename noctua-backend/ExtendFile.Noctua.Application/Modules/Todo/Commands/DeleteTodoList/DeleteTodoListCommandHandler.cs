using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.DeleteTodoList;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.DeleteTodoList;

public class DeleteTodoListCommandHandler : IRequestHandler<DeleteTodoListCommand, ErrorOr<Deleted>>
{
    private readonly DeleteTodoListUseCase _useCase;

    public DeleteTodoListCommandHandler(DeleteTodoListUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteTodoListCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
