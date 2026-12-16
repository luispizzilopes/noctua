using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.ListTodoLists;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Queries.ListTodoLists;

public class ListTodoListsQueryHandler : IRequestHandler<ListTodoListsQuery, ErrorOr<PaginedResult<TodoListResponse>>>
{
    private readonly ListTodoListsUseCase _useCase;

    public ListTodoListsQueryHandler(ListTodoListsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<TodoListResponse>>> Handle(ListTodoListsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Pagination, cancellationToken);
}
