## Why

Todo resultado de execução vira tarefa em um destino escolhido pelo usuário: um quadro Kanban ou uma TODO list (RN-K01, RN-K02). Os destinos precisam existir — com colunas, cartões e itens manipuláveis à mão — antes que automações apontem para eles e antes que o motor entregue resultados.

## What Changes

- Agregado `Board` com colunas (criar, renomear, reordenar, remover) e cartões (criar manualmente, editar, mover, arquivar, excluir).
- Agregado `TodoList` com itens pendentes ou concluídos (criar manualmente, editar, alternar, reordenar, excluir).
- Estrutura do conteúdo de uma tarefa (RN-K07): título, resumo, estado da execução, etiquetas, data, artefatos e vínculo opcional com execução e automação — campos preenchidos pela entrega de resultados em `add-result-delivery`.
- Marcação de "movido pelo usuário" no cartão, base para RN-K09.
- Exclusão de quadro ou lista bloqueada enquanto automação ativa apontar para ele (RN-K04), via `IDestinationUsageChecker`.
- Eventos em tempo real `CardChanged` e `TodoItemChanged` no hub.

## Capabilities

### New Capabilities
- `boards`: quadros Kanban, colunas e cartões (RN-K01, RN-K04, RN-K07, RN-K09, RN-K12).
- `todo-lists`: TODO lists e seus itens (RN-K02, RN-K04, RN-K07, RN-K12).

### Modified Capabilities
(nenhuma)

## Impact

- Domain/Application: módulos `Board` e `Todo`, value object `TaskContent` compartilhado.
- API: `BoardController`, `TodoController`; hub com dois novos eventos.
- Migration `AddBoardsAndTodoLists`. Depende de `setup-backend-foundation` e `add-local-instance-access`.
