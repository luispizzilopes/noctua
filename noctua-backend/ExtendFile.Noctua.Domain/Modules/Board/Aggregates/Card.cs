using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using ExtendFile.Noctua.Domain.Modules.Board.Events;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Board.Aggregates;

/// <summary>
/// Cartão de um quadro: o conteúdo da tarefa (RN-K07), a coluna e a posição fracionária nela.
/// Que a coluna pertence ao quadro é conferido por <see cref="Services.CardPlacementPolicy"/>.
/// <see cref="MovedByUser"/> é a base de RN-K09: depois que o usuário move o cartão, o sistema só atualiza o conteúdo.
/// </summary>
public class Card : AggregateRoot<Guid>
{
    public Guid BoardId { get; private set; }
    public Guid ColumnId { get; private set; }
    public double Position { get; private set; }
    public TaskContent Content { get; private set; } = null!;
    public bool MovedByUser { get; private set; }

    /// <summary>Chave de deduplicação das tarefas geradas por execução (RN-K10); nula nos cartões criados à mão.</summary>
    public string? DedupKey { get; private set; }
    public DateTime? ArchivedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public bool IsArchived => ArchivedAtUtc is not null;

    private Card() { }

    public static Card Create(Guid boardId, Guid columnId, TaskContent content, double position, DateTime nowUtc, string? dedupKey = null)
    {
        var card = new Card
        {
            Id = Guid.NewGuid(),
            BoardId = boardId,
            ColumnId = columnId,
            Position = position,
            Content = content,
            DedupKey = dedupKey,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
        card.AddEvent(new CardChanged(card.Id, boardId, CardChange.Created));
        return card;
    }

    public ErrorOr<Success> UpdateContent(TaskContent content, DateTime nowUtc)
    {
        if (IsArchived)
            return CardErrors.Archived;

        Content = content;
        UpdatedAtUtc = nowUtc;
        AddEvent(new CardChanged(Id, BoardId, CardChange.Updated));
        return Result.Success;
    }

    public void SetDedupKey(string? key) => DedupKey = key;

    /// <summary>Movimento feito pelo usuário (API): marca o cartão como "movido pelo usuário" (RN-K09).</summary>
    public ErrorOr<Success> MoveByUser(Guid columnId, double position, DateTime nowUtc)
    {
        if (IsArchived)
            return CardErrors.Archived;

        Place(columnId, position, nowUtc);
        MovedByUser = true;
        return Result.Success;
    }

    /// <summary>
    /// Movimento feito pelo sistema (entrega de resultados). Respeita a marcação: se o usuário já mexeu no cartão,
    /// ou ele está arquivado, não move e devolve <c>false</c> (RN-K09).
    /// </summary>
    public bool MoveBySystem(Guid columnId, double position, DateTime nowUtc)
    {
        if (MovedByUser || IsArchived)
            return false;

        Place(columnId, position, nowUtc);
        return true;
    }

    /// <summary>Muda de coluna porque a coluna original foi removida: não conta como movimento do usuário.</summary>
    public void RelocateAfterColumnRemoval(Guid columnId, double position, DateTime nowUtc)
        => Place(columnId, position, nowUtc);

    /// <summary>Renormalização das posições de uma coluna: a ordem não muda, então não há evento nem marcação.</summary>
    public void Reposition(double position) => Position = position;

    public void Archive(DateTime nowUtc)
    {
        if (IsArchived)
            return;

        ArchivedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
        AddEvent(new CardChanged(Id, BoardId, CardChange.Archived));
    }

    /// <summary>Chamado antes de remover o cartão, para o evento sair no commit.</summary>
    public void MarkDeleted() => AddEvent(new CardChanged(Id, BoardId, CardChange.Deleted));

    private void Place(Guid columnId, double position, DateTime nowUtc)
    {
        ColumnId = columnId;
        Position = position;
        UpdatedAtUtc = nowUtc;
        AddEvent(new CardChanged(Id, BoardId, CardChange.Moved));
    }
}
