using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.AddTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.AddTodoItem;

public class AddTodoItemCommandHandler : IRequestHandler<AddTodoItemCommand, ErrorOr<TodoItemResponse>>
{
    private readonly AddTodoItemUseCase _useCase;

    public AddTodoItemCommandHandler(AddTodoItemUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<TodoItemResponse>> Handle(AddTodoItemCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.TodoListId, command.Request, cancellationToken);
}
