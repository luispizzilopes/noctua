## 1. Resultado final

- [x] 1.1 VO `RunResult` e `RunResultAssembler` no `RunFinished`; verificar com teste montando o resultado de uma execução com PR, bloqueio e itens não processados
- [x] 1.2 `GET /runs/{id}/result`; verificar com teste de integração

## 2. Estratégias de entrega

- [x] 2.1 `ITaskDestination` com `KanbanDestination` (coluna por estado, `MoveBySystem`) e `TodoDestination` (item pendente); verificar com testes de Application
- [x] 2.2 `ITaskCreationStrategy` para os quatro modos e regras de Pulada, sem ação e aprovação; verificar com testes por modo
- [x] 2.3 `ItemSourceField` na automação com validação de ativação; verificar 400/ativação recusada sem o campo no modo por item
- [x] 2.4 `RunTaskLink` e idempotência; verificar que reprocessar o mesmo evento não duplica

## 3. Deduplicação e movimento

- [x] 3.1 `DedupKey` (PR, URL, título normalizado) e anotação de recorrência; verificar com testes de equivalência e de tarefa concluída
- [x] 3.2 Movimento automático respeitando `MovedByUser`; verificar com teste de integração do cenário "usuário moveu antes do fim"

## 4. Eventos e ações

- [x] 4.1 EventHandlers de `RunQueued`, `StepCompleted`, `ApprovalRequested`, `ActionBlocked`, `RunFinished`; verificar com teste de integração ponta a ponta no quadro
- [x] 4.2 Ações aprovar/rejeitar expostas na tarefa e `TriggerAutomationFromTaskCommand` com variáveis `tarefa.*`; verificar com teste de integração
- [x] 4.3 Reprocessamento de entregas faltantes no `StartupRecoveryJob`; verificar simulando queda entre fim da execução e entrega
- [x] 4.4 Migration `AddResultDelivery`; verificar em SQLite real
