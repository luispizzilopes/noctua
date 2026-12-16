using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.CreateTodoList;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.CreateTodoList;

public class CreateTodoListCommandHandler : IRequestHandler<CreateTodoListCommand, ErrorOr<TodoListResponse>>
{
    private readonly CreateTodoListUseCase _useCase;

    public CreateTodoListCommandHandler(CreateTodoListUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<TodoListResponse>> Handle(CreateTodoListCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
