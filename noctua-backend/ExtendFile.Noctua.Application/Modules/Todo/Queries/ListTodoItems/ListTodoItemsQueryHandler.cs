using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.ListTodoItems;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Queries.ListTodoItems;

public class ListTodoItemsQueryHandler : IRequestHandler<ListTodoItemsQuery, ErrorOr<PaginedResult<TodoItemResponse>>>
{
    private readonly ListTodoItemsUseCase _useCase;

    public ListTodoItemsQueryHandler(ListTodoItemsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<TodoItemResponse>>> Handle(ListTodoItemsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.TodoListId, query.IncludeCompleted, query.Pagination, cancellationToken);
}
