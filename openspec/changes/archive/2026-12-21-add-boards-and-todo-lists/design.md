## Context

Primeiro módulo de negócio simples; serve também para validar o padrão completo (agregado → UseCase → controller → evento de domínio → SignalR). A entrega automática de resultados fica em `add-result-delivery`.

## Goals / Non-Goals

**Goals:** destinos manipuláveis à mão, conteúdo de tarefa comum aos dois tipos, tempo real.

**Non-Goals:** criação automática a partir de execuções, deduplicação (RN-K10), botões de aprovar/rejeitar no cartão (RN-K06) — todos em `add-result-delivery`.

## Decisions

- **`TaskContent` como value object compartilhado** (Domain `Modules/Shared` ou `Board/ValueObjects` reaproveitado pelo `Todo`) com `RunRef?`, `AutomationRef?`, `RunState?`, `Artifacts`, `Labels`. Evita divergência entre cartão e item.
- **Ordenação por posição fracionária** (`double Position`) para mover sem renumerar a coluna inteira; renormalização quando a distância fica menor que 1e-6.
- **Cartões pertencem ao agregado `Board`**? Um quadro pode acumular milhares de cartões. Decisão: `Board` é raiz para colunas; `Card` é agregado próprio com `BoardId`/`ColumnId`, validado por serviço de domínio `CardPlacementPolicy` (coluna pertence ao quadro). Alternativa (cartões dentro de `Board`) carregaria o quadro inteiro a cada movimento. O mesmo para `TodoItem` com `TodoListId`.
- **`MovedByUser`** é marcado apenas pelo `MoveCardUseCase` chamado pela API; a entrega de resultados usa outro método de domínio (`Card.MoveBySystem`) que respeita a marcação.
- **`IDestinationUsageChecker`** e `IColumnUsageChecker` com implementação nula até `add-automation-authoring`.
- **Eventos**: `CardChanged`/`TodoItemChanged` gerados por domain events → EventHandler → `IRealtimeNotifier`.

## Risks / Trade-offs

- [Cartão como agregado separado permite inconsistência se a coluna for removida em paralelo] → a remoção de coluna move os cartões na mesma transação e usa concorrência otimista no `Board`.

## Migration Plan

Migration `AddBoardsAndTodoLists` cria `Boards`, `BoardColumns`, `Cards`, `TodoLists`, `TodoItems`.
