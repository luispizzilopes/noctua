using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.DeleteTodoItem;

public class DeleteTodoItemUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public DeleteTodoItemUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(Guid todoListId, Guid itemId, CancellationToken cancellationToken = default)
    {
        var item = await _unitOfWork.TodoItemRepository.GetByIdAsync(todoListId, itemId, cancellationToken);
        if (item is null)
            return TodoErrors.ItemNotFound;

        item.MarkDeleted();
        _unitOfWork.TodoItemRepository.Remove(item);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
