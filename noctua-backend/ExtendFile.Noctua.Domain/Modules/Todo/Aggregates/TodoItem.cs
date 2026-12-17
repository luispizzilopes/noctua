using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Todo.Enums;
using ExtendFile.Noctua.Domain.Modules.Todo.Events;

namespace ExtendFile.Noctua.Domain.Modules.Todo.Aggregates;

/// <summary>Item de uma TODO list: o mesmo conteúdo de tarefa dos cartões (RN-K07) e só dois estados (RN-K02).</summary>
public class TodoItem : AggregateRoot<Guid>
{
    public Guid TodoListId { get; private set; }
    public double Position { get; private set; }
    public TaskContent Content { get; private set; } = null!;
    public TodoItemStatus Status { get; private set; } = TodoItemStatus.Pending;

    /// <summary>Chave de deduplicação das tarefas geradas por execução (RN-K10); nula nos itens criados à mão.</summary>
    public string? DedupKey { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private TodoItem() { }

    public static TodoItem Create(Guid todoListId, TaskContent content, double position, DateTime nowUtc, string? dedupKey = null)
    {
        var item = new TodoItem
        {
            Id = Guid.NewGuid(),
            TodoListId = todoListId,
            Position = position,
            Content = content,
            DedupKey = dedupKey,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
        item.AddEvent(new TodoItemChanged(item.Id, todoListId, TodoItemChange.Created));
        return item;
    }

    public void SetDedupKey(string? key) => DedupKey = key;

    public void UpdateContent(TaskContent content, DateTime nowUtc)
    {
        Content = content;
        UpdatedAtUtc = nowUtc;
        AddEvent(new TodoItemChanged(Id, TodoListId, TodoItemChange.Updated));
    }

    /// <summary>Pendente ↔ concluído; ao concluir registra a data de conclusão, ao reabrir a limpa.</summary>
    public void Toggle(DateTime nowUtc)
    {
        if (Status == TodoItemStatus.Pending)
        {
            Status = TodoItemStatus.Completed;
            CompletedAtUtc = nowUtc;
            AddEvent(new TodoItemChanged(Id, TodoListId, TodoItemChange.Completed));
        }
        else
        {
            Status = TodoItemStatus.Pending;
            CompletedAtUtc = null;
            AddEvent(new TodoItemChanged(Id, TodoListId, TodoItemChange.Reopened));
        }

        UpdatedAtUtc = nowUtc;
    }

    public void Move(double position, DateTime nowUtc)
    {
        Position = position;
        UpdatedAtUtc = nowUtc;
        AddEvent(new TodoItemChanged(Id, TodoListId, TodoItemChange.Moved));
    }

    /// <summary>Renormalização das posições da lista: a ordem não muda, então não há evento.</summary>
    public void Reposition(double position) => Position = position;

    /// <summary>Chamado antes de remover o item, para o evento sair no commit.</summary>
    public void MarkDeleted() => AddEvent(new TodoItemChanged(Id, TodoListId, TodoItemChange.Deleted));
}
