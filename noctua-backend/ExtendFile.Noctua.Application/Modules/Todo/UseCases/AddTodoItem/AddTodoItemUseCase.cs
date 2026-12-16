using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.AddTodoItem;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.AddTodoItem;

public class AddTodoItemUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public AddTodoItemUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<TodoItemResponse>> ExecuteAsync(Guid todoListId, AddTodoItemRequest request, CancellationToken cancellationToken = default)
    {
        if (!await _unitOfWork.TodoListRepository.ExistsAsync(todoListId, cancellationToken))
            return TodoErrors.NotFound;

        var content = TaskContent.CreateManual(request.Title, request.Summary, request.Labels, request.Date, request.Artifacts);
        if (content.IsError)
            return content.Errors;

        // Item novo entra no fim da lista.
        var positions = await _unitOfWork.TodoItemRepository.GetPositionsAsync(todoListId, null, cancellationToken);
        var item = TodoItemAggregate.Create(todoListId, content.Value, FractionalPosition.Bottom(positions), _clock.UtcNow);

        await _unitOfWork.TodoItemRepository.AddAsync(item, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return TodoItemResponse.From(item);
    }
}
