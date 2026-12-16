using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;

namespace ExtendFile.Noctua.Domain.Modules.Board.Services;

/// <summary>O cartão só pode ficar em coluna do próprio quadro (Card e Board são agregados separados).</summary>
public static class CardPlacementPolicy
{
    public static ErrorOr<Success> EnsureColumnBelongsToBoard(BoardAggregate board, Guid columnId)
        => board.FindColumn(columnId) is null ? BoardErrors.ColumnNotFound : Result.Success;
}
