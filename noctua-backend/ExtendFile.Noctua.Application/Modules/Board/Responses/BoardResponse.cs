using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.Responses;

public record BoardResponse(Guid Id, string Name, IReadOnlyList<ColumnResponse> Columns, DateTime CreatedAtUtc, DateTime UpdatedAtUtc)
{
    public static BoardResponse From(BoardAggregate board) => new(
        board.Id,
        board.Name,
        board.Columns.OrderBy(c => c.Position).Select(c => new ColumnResponse(c.Id, c.Name, c.Position)).ToList(),
        board.CreatedAtUtc,
        board.UpdatedAtUtc);
}

public record ColumnResponse(Guid Id, string Name, int Position);
