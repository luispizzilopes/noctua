using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Tasks;

public sealed record TaskInfo(TaskKind Kind, Guid Id, Guid ContainerId, TaskContent Content);

/// <summary>Acha uma tarefa (cartão ou item) sem precisar saber o quadro ou a lista, e a execução que a criou (RN-K11).</summary>
public class TaskLookup
{
    private readonly IUnitOfWork _unitOfWork;

    public TaskLookup(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    /// <summary>"card" ou "todo-item", como aparece na rota.</summary>
    public static ErrorOr<TaskKind> ParseKind(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "card" or "cards" => TaskKind.Card,
        "todo-item" or "todo-items" => TaskKind.TodoItem,
        _ => RunErrors.TaskKindInvalid
    };

    public async Task<ErrorOr<TaskInfo>> FindAsync(string kind, Guid id, CancellationToken cancellationToken)
    {
        var parsed = ParseKind(kind);
        if (parsed.IsError)
            return parsed.Errors;

        if (parsed.Value == TaskKind.Card)
        {
            var card = await _unitOfWork.CardRepository.FindByIdAsync(id, cancellationToken);
            return card is null ? RunErrors.TaskNotFound : new TaskInfo(TaskKind.Card, card.Id, card.BoardId, card.Content);
        }

        var item = await _unitOfWork.TodoItemRepository.FindByIdAsync(id, cancellationToken);
        return item is null ? RunErrors.TaskNotFound : new TaskInfo(TaskKind.TodoItem, item.Id, item.TodoListId, item.Content);
    }

    /// <summary>A execução que criou a tarefa (o vínculo dela com o conteúdo); tarefas manuais não têm.</summary>
    public async Task<ErrorOr<(TaskInfo Task, Run Run)>> FindRunAsync(string kind, Guid id, CancellationToken cancellationToken)
    {
        var task = await FindAsync(kind, id, cancellationToken);
        if (task.IsError)
            return task.Errors;

        if (task.Value.Content.RunId is not { } runId)
            return RunErrors.TaskNotFromRun;

        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        return run is null ? RunErrors.TaskNotFromRun : (task.Value, run);
    }
}
