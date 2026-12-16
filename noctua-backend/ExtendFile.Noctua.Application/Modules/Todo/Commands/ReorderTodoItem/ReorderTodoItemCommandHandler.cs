using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.ReorderTodoItem;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.ReorderTodoItem;

public class ReorderTodoItemCommandHandler : IRequestHandler<ReorderTodoItemCommand, ErrorOr<TodoItemResponse>>
{
    private readonly ReorderTodoItemUseCase _useCase;

    public ReorderTodoItemCommandHandler(ReorderTodoItemUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<TodoItemResponse>> Handle(ReorderTodoItemCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.TodoListId, command.ItemId, command.Request, cancellationToken);
}
