using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Board.Constants;

public static class BoardErrors
{
    public static readonly Error NotFound = Error.NotFound("Board.NotFound", "Quadro não encontrado.");

    public static readonly Error NameInUse = Error.Conflict(
        "Board.NameInUse", "Já existe um quadro com esse nome.");

    public static readonly Error NameInvalid = Error.Validation(
        "Board.Name",
        $"O nome é obrigatório e deve ter no máximo {Aggregates.Board.NameMaxLength} caracteres.");

    public static readonly Error ColumnNotFound = Error.NotFound(
        "Board.Column.NotFound", "Coluna não encontrada nesse quadro.");

    public static readonly Error ColumnNameInUse = Error.Conflict(
        "Board.Column.NameInUse", "Já existe uma coluna com esse nome neste quadro.");

    public static readonly Error ColumnNameInvalid = Error.Validation(
        "Board.Column.Name",
        $"O nome da coluna é obrigatório e deve ter no máximo {Aggregates.Board.ColumnNameMaxLength} caracteres.");

    public static readonly Error TooManyColumns = Error.Validation(
        "Board.Column.Limit", $"Um quadro pode ter no máximo {Aggregates.Board.MaxColumns} colunas.");

    public static readonly Error LastColumn = Error.Conflict(
        "Board.Column.Last", "O quadro precisa ter ao menos uma coluna; a última não pode ser removida.");

    public static readonly Error ColumnNotEmpty = Error.Conflict(
        "Board.Column.NotEmpty",
        "A coluna tem cartões. Informe a coluna de destino para movê-los antes de remover.");

    public static readonly Error DestinationInvalid = Error.Validation(
        "Board.Column.Destination",
        "A coluna de destino deve ser outra coluna do mesmo quadro.");

    public static readonly Error ColumnOrderInvalid = Error.Validation(
        "Board.Column.Order",
        "A nova ordem deve listar todas as colunas do quadro, cada uma uma única vez.");

    public static Error InUse(IEnumerable<string> automations) => Error.Conflict(
        "Board.InUse",
        $"O quadro é usado pelas automações ativas: {string.Join(", ", automations)}.");

    public static Error ColumnInUse(IEnumerable<string> automations) => Error.Conflict(
        "Board.Column.InUse",
        $"A coluna é usada como coluna de entrada pelas automações ativas: {string.Join(", ", automations)}.");
}
