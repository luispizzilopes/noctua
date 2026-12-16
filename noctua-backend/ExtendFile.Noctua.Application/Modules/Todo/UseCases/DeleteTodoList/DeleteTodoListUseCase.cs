using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Todo.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Application.Modules.Todo.UseCases.DeleteTodoList;

public class DeleteTodoListUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDestinationUsageChecker _usageChecker;

    public DeleteTodoListUseCase(IUnitOfWork unitOfWork, IDestinationUsageChecker usageChecker)
    {
        _unitOfWork = unitOfWork;
        _usageChecker = usageChecker;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var list = await _unitOfWork.TodoListRepository.GetByIdAsync(id, cancellationToken);
        if (list is null)
            return TodoErrors.NotFound;

        var automations = await _usageChecker.GetActiveAutomationNamesAsync(id, cancellationToken);
        if (automations.Count > 0)
            return TodoErrors.InUse(automations);

        // Os itens saem junto, por cascata no banco.
        _unitOfWork.TodoListRepository.Remove(list);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
