using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.UpdateTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.UpdateTodoItem;

public class UpdateTodoItemCommandHandler : IRequestHandler<UpdateTodoItemCommand, ErrorOr<TodoItemResponse>>
{
    private readonly UpdateTodoItemUseCase _useCase;

    public UpdateTodoItemCommandHandler(UpdateTodoItemUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<TodoItemResponse>> Handle(UpdateTodoItemCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.TodoListId, command.ItemId, command.Request, cancellationToken);
}
