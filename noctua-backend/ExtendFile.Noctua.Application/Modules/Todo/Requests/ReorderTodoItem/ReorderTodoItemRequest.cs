namespace ExtendFile.Noctua.Application.Modules.Todo.Requests.ReorderTodoItem;

/// <param name="Index">Posição na lista entre os demais itens (0 = topo). Além do fim, vai para o fim.</param>
public record ReorderTodoItemRequest(int Index);
