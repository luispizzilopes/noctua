## Context

Os destinos existem (`add-boards-and-todo-lists`) e o motor emite `RunQueued`, `StepCompleted`, `ApprovalRequested`, `ActionBlocked`, `RunStateChanged` e `RunFinished`. A entrega é feita por EventHandlers, fora da transação do `Run`, para que falha na entrega não quebre a execução.

## Goals / Non-Goals

**Goals:** entrega idempotente por evento, estratégias por modo, deduplicação, ações a partir da tarefa.

**Non-Goals:** notificações (`add-notifications`), resumo diário como tarefa (RN-N12, em `add-notifications`).

## Decisions

- **Strategy duplo**: `ITaskCreationStrategy` (por `TaskCreationMode`) decide **quais** tarefas criar ou atualizar a partir de um evento; `ITaskDestination` (`KanbanDestination`, `TodoDestination`) sabe **como** gravar em cada destino. Combinação resolvida por fábrica.
- **Idempotência**: vínculo `RunTaskLink { RunId, StepRunId?, ItemKey?, TaskKind, TaskId }`. Reprocessar um evento encontra o vínculo e atualiza em vez de criar.
- **Deduplicação**: `DedupKey` calculada (PR > URL principal > título normalizado) e gravada na tarefa; busca indexada por `(AutomationId, DedupKey, NotDone)`. Recorrências em lista `Recurrences` no `TaskContent`.
- **Movimento**: `Card.MoveBySystem(coluna)` não faz nada quando `MovedByUser` é verdadeiro (já previsto no domínio de Board).
- **`ItemSourceField`**: novo campo na configuração de comportamento da automação (chave da etapa + campo), exigido na ativação quando o modo é "uma por item" e não há repetição.
- **Resultado final** como VO `RunResult` montado por `RunResultAssembler` no `RunFinished` e persistido em JSON no `Run`, para consulta sem reler o log.
- **Disparo a partir da tarefa**: `TriggerAutomationFromTaskCommand` usa `RunAdmissionService` com gatilho "manual a partir de tarefa" e variáveis `tarefa.*`.
- **Falha na entrega** (destino excluído no meio) → registra aviso no resultado e emite evento para notificação; não muda o estado da execução.

## Risks / Trade-offs

- [EventHandlers fora da transação podem perder entrega se o processo cair] → `StartupRecoveryJob` reprocessa execuções finais sem `RunTaskLink` esperado nas últimas 24 h.
- [Título normalizado pode juntar tarefas diferentes] → só compara com tarefas não concluídas da mesma automação.

## Migration Plan

Migration `AddResultDelivery` cria `RunTaskLinks`, coluna `DedupKey` em `Cards` e `TodoItems`, `ResultJson` em `Runs` e `ItemSourceField` em `Automations`.
