using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.ListTodoItems;

public class ListTodoItemsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListTodoItemsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PaginedResult<TodoItemResponse>>> ExecuteAsync(Guid todoListId, bool includeCompleted, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        if (!await _unitOfWork.TodoListRepository.ExistsAsync(todoListId, cancellationToken))
            return TodoErrors.NotFound;

        var page = await _unitOfWork.TodoItemRepository.ListAsync(todoListId, includeCompleted, pagination, cancellationToken);

        return new PaginedResult<TodoItemResponse>
        {
            Items = page.Items.Select(TodoItemResponse.From).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
