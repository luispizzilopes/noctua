using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.UpdateTodoItem;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.UpdateTodoItem;

public class UpdateTodoItemUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public UpdateTodoItemUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<TodoItemResponse>> ExecuteAsync(Guid todoListId, Guid itemId, UpdateTodoItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = await _unitOfWork.TodoItemRepository.GetByIdAsync(todoListId, itemId, cancellationToken);
        if (item is null)
            return TodoErrors.ItemNotFound;

        var content = item.Content.Edit(request.Title, request.Summary, request.Labels, request.Date, request.Artifacts);
        if (content.IsError)
            return content.Errors;

        item.UpdateContent(content.Value, _clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);

        return TodoItemResponse.From(item);
    }
}
