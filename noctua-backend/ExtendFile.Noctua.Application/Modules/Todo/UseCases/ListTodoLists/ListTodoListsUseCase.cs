using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.ListTodoLists;

public class ListTodoListsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListTodoListsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PaginedResult<TodoListResponse>>> ExecuteAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var page = await _unitOfWork.TodoListRepository.ListAsync(pagination, cancellationToken);

        return new PaginedResult<TodoListResponse>
        {
            Items = page.Items.Select(TodoListResponse.From).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
