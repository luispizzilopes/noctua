using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.ToggleTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.ToggleTodoItem;

public class ToggleTodoItemCommandHandler : IRequestHandler<ToggleTodoItemCommand, ErrorOr<TodoItemResponse>>
{
    private readonly ToggleTodoItemUseCase _useCase;

    public ToggleTodoItemCommandHandler(ToggleTodoItemUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<TodoItemResponse>> Handle(ToggleTodoItemCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.TodoListId, command.ItemId, cancellationToken);
}
