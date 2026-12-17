using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Todo.Enums;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Delivery;

/// <param name="ContainerId">O quadro ou a lista em que a tarefa está.</param>
public sealed record TaskRef(TaskKind Kind, Guid Id, Guid ContainerId);

public sealed record TaskView(TaskRef Ref, TaskContent Content);

/// <summary>
/// Sabe <b>como</b> gravar uma tarefa em um tipo de destino: cartão num quadro (com a coluna do estado) ou item numa TODO list.
/// O que criar e quando é decidido pelas <see cref="ITaskCreationStrategy"/>.
/// </summary>
public interface ITaskDestination
{
    DestinationKind Kind { get; }

    Task<bool> ExistsAsync(Guid destinationId, CancellationToken cancellationToken);

    Task<TaskView?> LoadAsync(TaskRef task, CancellationToken cancellationToken);

    /// <summary>Tarefa não concluída da automação com a mesma chave de deduplicação (RN-K10).</summary>
    Task<TaskView?> FindOpenByDedupKeyAsync(Guid automationId, string dedupKey, CancellationToken cancellationToken);

    Task<TaskRef> CreateAsync(
        Guid destinationId, TaskContent content, string dedupKey, AutomationAggregate? automation, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Atualiza o conteúdo e, no quadro, leva o cartão à coluna do estado, a não ser que o usuário já o tenha movido (RN-K09).</summary>
    Task UpdateAsync(
        TaskRef task, TaskContent content, string dedupKey, AutomationAggregate automation, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Remove a tarefa se ninguém mexeu nela (cartão não movido nem arquivado, item pendente). Devolve se removeu.</summary>
    Task<bool> RemoveIfUntouchedAsync(TaskRef task, CancellationToken cancellationToken);
}

public sealed class KanbanDestination : ITaskDestination
{
    private readonly IUnitOfWork _unitOfWork;

    public KanbanDestination(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public DestinationKind Kind => DestinationKind.Board;

    public async Task<bool> ExistsAsync(Guid destinationId, CancellationToken cancellationToken)
        => await _unitOfWork.BoardRepository.GetByIdAsync(destinationId, cancellationToken) is not null;

    public async Task<TaskView?> LoadAsync(TaskRef task, CancellationToken cancellationToken)
    {
        var card = await _unitOfWork.CardRepository.FindByIdAsync(task.Id, cancellationToken);
        return card is null ? null : new TaskView(new TaskRef(TaskKind.Card, card.Id, card.BoardId), card.Content);
    }

    public async Task<TaskView?> FindOpenByDedupKeyAsync(Guid automationId, string dedupKey, CancellationToken cancellationToken)
    {
        var card = await _unitOfWork.CardRepository.FindOpenByDedupKeyAsync(automationId, dedupKey, cancellationToken);
        return card is null ? null : new TaskView(new TaskRef(TaskKind.Card, card.Id, card.BoardId), card.Content);
    }

    public async Task<TaskRef> CreateAsync(
        Guid destinationId, TaskContent content, string dedupKey, AutomationAggregate? automation, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var board = (await _unitOfWork.BoardRepository.GetByIdAsync(destinationId, cancellationToken))!;
        var column = EntryColumn(board, automation, content.RunState);

        var positions = await _unitOfWork.CardRepository.GetPositionsAsync(column, null, cancellationToken);
        var card = Domain.Modules.Board.Aggregates.Card.Create(board.Id, column, content, FractionalPosition.Top(positions), nowUtc, dedupKey);
        await _unitOfWork.CardRepository.AddAsync(card, cancellationToken);
        return new TaskRef(TaskKind.Card, card.Id, board.Id);
    }

    public async Task UpdateAsync(
        TaskRef task, TaskContent content, string dedupKey, AutomationAggregate automation, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var card = await _unitOfWork.CardRepository.FindByIdAsync(task.Id, cancellationToken);
        if (card is null)
            return;

        card.SetDedupKey(dedupKey);
        if (card.Content != content)
            card.UpdateContent(content, nowUtc);

        // Só o conteúdo muda depois que o usuário mexeu no cartão: MoveBySystem recusa sozinho (RN-K09).
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(card.BoardId, cancellationToken);
        if (board is null)
            return;

        var column = EntryColumn(board, automation, content.RunState);
        if (column != card.ColumnId && !card.MovedByUser && !card.IsArchived)
        {
            var positions = await _unitOfWork.CardRepository.GetPositionsAsync(column, card.Id, cancellationToken);
            card.MoveBySystem(column, FractionalPosition.Top(positions), nowUtc);
        }
    }

    public async Task<bool> RemoveIfUntouchedAsync(TaskRef task, CancellationToken cancellationToken)
    {
        var card = await _unitOfWork.CardRepository.FindByIdAsync(task.Id, cancellationToken);
        if (card is null || card.MovedByUser || card.IsArchived)
            return false;

        card.MarkDeleted();
        _unitOfWork.CardRepository.Remove(card);
        return true;
    }

    /// <summary>A coluna configurada para o estado da execução; sem configuração, a primeira do quadro (RN-K08).</summary>
    private static Guid EntryColumn(Domain.Modules.Board.Aggregates.Board board, AutomationAggregate? automation, TaskRunState? state)
    {
        var configured = state is { } s ? automation?.EntryColumns.FirstOrDefault(e => e.State == s)?.ColumnId : null;
        if (configured is { } id && board.FindColumn(id) is not null)
            return id;

        return board.Columns.OrderBy(c => c.Position).First().Id;
    }
}

public sealed class TodoDestination : ITaskDestination
{
    private readonly IUnitOfWork _unitOfWork;

    public TodoDestination(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public DestinationKind Kind => DestinationKind.TodoList;

    public Task<bool> ExistsAsync(Guid destinationId, CancellationToken cancellationToken)
        => _unitOfWork.TodoListRepository.ExistsAsync(destinationId, cancellationToken);

    public async Task<TaskView?> LoadAsync(TaskRef task, CancellationToken cancellationToken)
    {
        var item = await _unitOfWork.TodoItemRepository.FindByIdAsync(task.Id, cancellationToken);
        return item is null ? null : new TaskView(new TaskRef(TaskKind.TodoItem, item.Id, item.TodoListId), item.Content);
    }

    public async Task<TaskView?> FindOpenByDedupKeyAsync(Guid automationId, string dedupKey, CancellationToken cancellationToken)
    {
        var item = await _unitOfWork.TodoItemRepository.FindOpenByDedupKeyAsync(automationId, dedupKey, cancellationToken);
        return item is null ? null : new TaskView(new TaskRef(TaskKind.TodoItem, item.Id, item.TodoListId), item.Content);
    }

    public async Task<TaskRef> CreateAsync(
        Guid destinationId, TaskContent content, string dedupKey, AutomationAggregate? automation, DateTime nowUtc, CancellationToken cancellationToken)
    {
        // Em TODO list o item nasce pendente, no topo (RN-K08).
        var positions = await _unitOfWork.TodoItemRepository.GetPositionsAsync(destinationId, null, cancellationToken);
        var item = Domain.Modules.Todo.Aggregates.TodoItem.Create(destinationId, content, FractionalPosition.Top(positions), nowUtc, dedupKey);
        await _unitOfWork.TodoItemRepository.AddAsync(item, cancellationToken);
        return new TaskRef(TaskKind.TodoItem, item.Id, destinationId);
    }

    public async Task UpdateAsync(
        TaskRef task, TaskContent content, string dedupKey, AutomationAggregate automation, DateTime nowUtc, CancellationToken cancellationToken)
    {
        var item = await _unitOfWork.TodoItemRepository.FindByIdAsync(task.Id, cancellationToken);
        if (item is null)
            return;

        item.SetDedupKey(dedupKey);
        if (item.Content != content)
            item.UpdateContent(content, nowUtc);
    }

    public async Task<bool> RemoveIfUntouchedAsync(TaskRef task, CancellationToken cancellationToken)
    {
        var item = await _unitOfWork.TodoItemRepository.FindByIdAsync(task.Id, cancellationToken);
        if (item is null || item.Status != TodoItemStatus.Pending)
            return false;

        item.MarkDeleted();
        _unitOfWork.TodoItemRepository.Remove(item);
        return true;
    }
}
