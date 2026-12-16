namespace ExtendFile.Noctua.Application.Modules.Board.Requests.ReorderColumns;

/// <param name="ColumnIds">Todas as colunas do quadro, na nova ordem, cada uma uma vez.</param>
public record ReorderColumnsRequest(IReadOnlyList<Guid> ColumnIds);
