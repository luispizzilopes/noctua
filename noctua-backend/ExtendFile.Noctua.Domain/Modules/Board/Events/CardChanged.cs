using ExtendFile.Noctua.BuildingBlocks.Common.Interfaces.Events;

namespace ExtendFile.Noctua.Domain.Modules.Board.Events;

public enum CardChange
{
    Created = 1,
    Updated = 2,
    Moved = 3,
    Archived = 4,
    Deleted = 5
}

/// <summary>Cartão criado, alterado, movido, arquivado ou removido, por qualquer origem (usuário ou execução).</summary>
public record CardChanged(Guid CardId, Guid BoardId, CardChange Change) : IDomainEvent;
