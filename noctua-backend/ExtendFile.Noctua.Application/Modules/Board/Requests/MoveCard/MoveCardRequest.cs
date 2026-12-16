namespace ExtendFile.Noctua.Application.Modules.Board.Requests.MoveCard;

/// <param name="ColumnId">Coluna de destino, do mesmo quadro.</param>
/// <param name="Index">Posição na coluna entre os demais cartões ativos (0 = topo). Além do fim, vai para o fim.</param>
public record MoveCardRequest(Guid ColumnId, int Index = 0);
