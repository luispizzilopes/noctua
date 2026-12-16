using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Application.Modules.Todo.Requests.CreateTodoList;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.CreateTodoList;

public class CreateTodoListUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public CreateTodoListUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<TodoListResponse>> ExecuteAsync(CreateTodoListRequest request, CancellationToken cancellationToken = default)
    {
        var list = TodoListAggregate.Create(request.Name, _clock.UtcNow);
        if (list.IsError)
            return list.Errors;

        if (await _unitOfWork.TodoListRepository.ExistsByNameAsync(list.Value.Name, cancellationToken))
            return TodoErrors.NameInUse;

        await _unitOfWork.TodoListRepository.AddAsync(list.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return TodoListResponse.From(list.Value);
    }
}
