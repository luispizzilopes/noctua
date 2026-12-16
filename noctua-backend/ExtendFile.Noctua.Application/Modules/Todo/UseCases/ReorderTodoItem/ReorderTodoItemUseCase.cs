using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.ReorderTodoItem;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.ReorderTodoItem;

public class ReorderTodoItemUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ReorderTodoItemUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<TodoItemResponse>> ExecuteAsync(Guid todoListId, Guid itemId, ReorderTodoItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = await _unitOfWork.TodoItemRepository.GetByIdAsync(todoListId, itemId, cancellationToken);
        if (item is null)
            return TodoErrors.ItemNotFound;

        var positions = await _unitOfWork.TodoItemRepository.GetPositionsAsync(todoListId, itemId, cancellationToken);
        var (position, needsRenormalization) = FractionalPosition.At(positions, request.Index);

        if (needsRenormalization)
        {
            // Acabou o espaço entre os vizinhos: renumera a lista inteira, deixando o item no índice pedido.
            var others = await _unitOfWork.TodoItemRepository.GetAllInListAsync(todoListId, itemId, cancellationToken);
            var index = Math.Clamp(request.Index, 0, others.Count);
            for (var i = 0; i < others.Count; i++)
                others[i].Reposition(FractionalPosition.Renormalized(i < index ? i : i + 1));
            position = FractionalPosition.Renormalized(index);
        }

        item.Move(position, _clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);

        return TodoItemResponse.From(item);
    }
}
