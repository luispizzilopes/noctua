using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Board.Constants;

public static class CardErrors
{
    public static readonly Error NotFound = Error.NotFound("Card.NotFound", "Cartão não encontrado.");

    public static readonly Error Archived = Error.Conflict(
        "Card.Archived", "O cartão está arquivado e não pode ser alterado nem movido.");
}
