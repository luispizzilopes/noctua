using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Board.Aggregates;

/// <summary>
/// Quadro Kanban (RN-K01): nome e colunas. Os cartões são agregados próprios (um quadro acumula milhares)
/// e a coluna removida tem seus cartões movidos na mesma transação; toda alteração de coluna atualiza
/// <see cref="UpdatedAtUtc"/>, o que faz duas alterações simultâneas colidirem na versão do quadro.
/// </summary>
public class Board : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;
    public const int ColumnNameMaxLength = 50;
    public const int MaxColumns = 20;

    public static readonly IReadOnlyList<string> DefaultColumnNames = ["A fazer", "Para revisar", "Problemas", "Concluído"];

    private readonly List<BoardColumn> _columns = [];

    public string Name { get; private set; } = string.Empty;
    public IReadOnlyList<BoardColumn> Columns => _columns;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private Board() { }

    /// <param name="columnNames">Nulo ou vazio: as quatro colunas padrão.</param>
    public static ErrorOr<Board> Create(string name, IEnumerable<string>? columnNames, DateTime nowUtc)
    {
        var errors = new List<Error>();
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is 0 or > NameMaxLength)
            errors.Add(BoardErrors.NameInvalid);

        var names = (columnNames ?? []).Select(n => n?.Trim() ?? string.Empty).ToList();
        if (names.Count == 0)
            names = DefaultColumnNames.ToList();

        if (names.Count > MaxColumns)
            errors.Add(BoardErrors.TooManyColumns);
        if (names.Any(n => n.Length is 0 or > ColumnNameMaxLength))
            errors.Add(BoardErrors.ColumnNameInvalid);
        else if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
            errors.Add(BoardErrors.ColumnNameInUse);

        if (errors.Count > 0)
            return errors;

        var board = new Board { Id = Guid.NewGuid(), Name = trimmedName, CreatedAtUtc = nowUtc, UpdatedAtUtc = nowUtc };
        for (var i = 0; i < names.Count; i++)
            board._columns.Add(new BoardColumn(names[i], i));

        return board;
    }

    public ErrorOr<Success> Rename(string name, DateTime nowUtc)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NameMaxLength)
            return BoardErrors.NameInvalid;

        Name = trimmed;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    public BoardColumn? FindColumn(Guid columnId) => _columns.FirstOrDefault(c => c.Id == columnId);

    public ErrorOr<BoardColumn> AddColumn(string name, DateTime nowUtc)
    {
        var validated = ValidateColumnName(name, exceptColumnId: null);
        if (validated.IsError)
            return validated.Errors;
        if (_columns.Count >= MaxColumns)
            return BoardErrors.TooManyColumns;

        var column = new BoardColumn(validated.Value, _columns.Count);
        _columns.Add(column);
        UpdatedAtUtc = nowUtc;
        return column;
    }

    public ErrorOr<Success> RenameColumn(Guid columnId, string name, DateTime nowUtc)
    {
        var column = FindColumn(columnId);
        if (column is null)
            return BoardErrors.ColumnNotFound;

        var validated = ValidateColumnName(name, columnId);
        if (validated.IsError)
            return validated.Errors;

        column.Rename(validated.Value);
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>A nova ordem lista todas as colunas, cada uma uma vez.</summary>
    public ErrorOr<Success> ReorderColumns(IReadOnlyList<Guid> orderedColumnIds, DateTime nowUtc)
    {
        if (orderedColumnIds.Count != _columns.Count
            || orderedColumnIds.Distinct().Count() != orderedColumnIds.Count
            || orderedColumnIds.Any(id => FindColumn(id) is null))
            return BoardErrors.ColumnOrderInvalid;

        for (var i = 0; i < orderedColumnIds.Count; i++)
            FindColumn(orderedColumnIds[i])!.Position = i;

        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>
    /// Remove a coluna. Quem chama informa se ela tem cartões (eles são outro agregado); com cartões é preciso
    /// uma coluna de destino, e quem chama os move na mesma transação.
    /// </summary>
    public ErrorOr<Success> RemoveColumn(Guid columnId, Guid? destinationColumnId, bool columnHasCards, DateTime nowUtc)
    {
        var column = FindColumn(columnId);
        if (column is null)
            return BoardErrors.ColumnNotFound;
        if (_columns.Count == 1)
            return BoardErrors.LastColumn;

        if (destinationColumnId is { } destinationId && (destinationId == columnId || FindColumn(destinationId) is null))
            return BoardErrors.DestinationInvalid;
        if (columnHasCards && destinationColumnId is null)
            return BoardErrors.ColumnNotEmpty;

        _columns.Remove(column);
        foreach (var (remaining, index) in _columns.OrderBy(c => c.Position).Select((c, i) => (c, i)))
            remaining.Position = index;

        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    private ErrorOr<string> ValidateColumnName(string name, Guid? exceptColumnId)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > ColumnNameMaxLength)
            return BoardErrors.ColumnNameInvalid;

        if (_columns.Any(c => c.Id != exceptColumnId && string.Equals(c.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
            return BoardErrors.ColumnNameInUse;

        return trimmed;
    }
}
