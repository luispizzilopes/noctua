using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Board.Requests.UpdateCard;

/// <summary>Documento completo do conteúdo; o estado da execução e os vínculos do cartão são preservados.</summary>
public record UpdateCardRequest(
    string Title,
    string? Summary = null,
    IReadOnlyList<string>? Labels = null,
    DateTime? Date = null,
    IReadOnlyList<TaskArtifact>? Artifacts = null);
