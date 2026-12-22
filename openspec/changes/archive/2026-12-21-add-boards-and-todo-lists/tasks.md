## 1. Domínio

- [x] 1.1 Value object `TaskContent` (título, resumo, estado da execução, etiquetas, data, artefatos, vínculos); verificar com testes de igualdade e limites de tamanho
- [x] 1.2 Agregado `Board` com colunas padrão, adicionar/renomear/reordenar/remover coluna e `BoardErrors`; verificar com testes (última coluna, nome repetido, remoção com destino)
- [x] 1.3 Agregado `Card` com `MoveByUser`/`MoveBySystem`, arquivar e posição fracionária; verificar com testes de marcação "movido pelo usuário"
- [x] 1.4 Agregados `TodoList` e `TodoItem` (alternar estado, reordenar) e `TodoErrors`; verificar com testes de Domain
- [x] 1.5 Interfaces `IDestinationUsageChecker` e `IColumnUsageChecker` (implementações nulas); verificar compilação

## 2. Persistência

- [x] 2.1 Configurações EF, repositórios e migration `AddBoardsAndTodoLists`; verificar em SQLite real
- [x] 2.2 Consulta paginada de cartões por quadro e de itens por lista com `AsNoTracking`; verificar com teste de integração

## 3. Casos de uso e API

- [x] 3.1 Commands de quadro e coluna (CreateBoard, RenameBoard, DeleteBoard, AddColumn, RenameColumn, ReorderColumns, RemoveColumn); verificar 409 com checker falso indicando uso
- [x] 3.2 Commands de cartão (CreateCard, UpdateCard, MoveCard, ArchiveCard, DeleteCard) e queries GetBoard, ListBoards; verificar com testes de integração
- [x] 3.3 Commands de lista e item (CreateTodoList, DeleteTodoList, AddItem, UpdateItem, ToggleItem, ReorderItem, DeleteItem) e GetTodoList, ListTodoLists; verificar com testes de integração
- [x] 3.4 `BoardController` e `TodoController`; verificar no Swagger

## 4. Tempo real

- [x] 4.1 EventHandlers publicando `CardChanged` e `TodoItemChanged` via `IRealtimeNotifier`; verificar com teste de integração usando cliente SignalR de teste
