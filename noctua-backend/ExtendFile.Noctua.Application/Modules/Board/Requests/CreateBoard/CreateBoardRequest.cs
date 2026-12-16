namespace ExtendFile.Noctua.Application.Modules.Board.Requests.CreateBoard;

/// <param name="Columns">Nomes das colunas, em ordem. Ausente ou vazio: "A fazer", "Para revisar", "Problemas" e "Concluído".</param>
public record CreateBoardRequest(string Name, IReadOnlyList<string>? Columns = null);
