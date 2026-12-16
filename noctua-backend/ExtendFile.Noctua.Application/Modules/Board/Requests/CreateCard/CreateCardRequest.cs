using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Board.Requests.CreateCard;

/// <summary>Cartão manual (RN-K12): sem vínculo com execução. Entra no topo da coluna.</summary>
public record CreateCardRequest(
    Guid ColumnId,
    string Title,
    string? Summary = null,
    IReadOnlyList<string>? Labels = null,
    DateTime? Date = null,
    IReadOnlyList<TaskArtifact>? Artifacts = null);
