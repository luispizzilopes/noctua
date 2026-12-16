using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.GetTodoList;

public class GetTodoListUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetTodoListUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<TodoListResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var list = await _unitOfWork.TodoListRepository.GetByIdAsync(id, cancellationToken);
        if (list is null)
            return TodoErrors.NotFound;

        return TodoListResponse.From(list);
    }
}
