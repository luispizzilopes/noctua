using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.Responses;

public record CardResponse(
    Guid Id,
    Guid BoardId,
    Guid ColumnId,
    double Position,
    string Title,
    string? Summary,
    TaskRunState? RunState,
    IReadOnlyList<string> Labels,
    DateTime? Date,
    IReadOnlyList<TaskArtifact> Artifacts,
    Guid? RunId,
    Guid? AutomationId,
    bool MovedByUser,
    DateTime? ArchivedAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    IReadOnlyList<TaskRecurrence> Recurrences)
{
    public static CardResponse From(CardAggregate card) => new(
        card.Id,
        card.BoardId,
        card.ColumnId,
        card.Position,
        card.Content.Title,
        card.Content.Summary,
        card.Content.RunState,
        card.Content.Labels,
        card.Content.DateUtc,
        card.Content.Artifacts,
        card.Content.RunId,
        card.Content.AutomationId,
        card.MovedByUser,
        card.ArchivedAtUtc,
        card.CreatedAtUtc,
        card.UpdatedAtUtc,
        card.Content.Recurrences);
}
