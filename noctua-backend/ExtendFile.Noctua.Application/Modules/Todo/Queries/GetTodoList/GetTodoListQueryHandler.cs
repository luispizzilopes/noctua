using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.UseCases.GetTodoList;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Todo.Queries.GetTodoList;

public class GetTodoListQueryHandler : IRequestHandler<GetTodoListQuery, ErrorOr<TodoListResponse>>
{
    private readonly GetTodoListUseCase _useCase;

    public GetTodoListQueryHandler(GetTodoListUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<TodoListResponse>> Handle(GetTodoListQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Id, cancellationToken);
}
