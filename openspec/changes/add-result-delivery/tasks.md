## 1. Resultado final

- [ ] 1.1 VO `RunResult` e `RunResultAssembler` no `RunFinished`; verificar com teste montando o resultado de uma execução com PR, bloqueio e itens não processados
- [ ] 1.2 `GET /runs/{id}/result`; verificar com teste de integração

## 2. Estratégias de entrega

- [ ] 2.1 `ITaskDestination` com `KanbanDestination` (coluna por estado, `MoveBySystem`) e `TodoDestination` (item pendente); verificar com testes de Application
- [ ] 2.2 `ITaskCreationStrategy` para os quatro modos e regras de Pulada, sem ação e aprovação; verificar com testes por modo
- [ ] 2.3 `ItemSourceField` na automação com validação de ativação; verificar 400/ativação recusada sem o campo no modo por item
- [ ] 2.4 `RunTaskLink` e idempotência; verificar que reprocessar o mesmo evento não duplica

## 3. Deduplicação e movimento

- [ ] 3.1 `DedupKey` (PR, URL, título normalizado) e anotação de recorrência; verificar com testes de equivalência e de tarefa concluída
- [ ] 3.2 Movimento automático respeitando `MovedByUser`; verificar com teste de integração do cenário "usuário moveu antes do fim"

## 4. Eventos e ações

- [ ] 4.1 EventHandlers de `RunQueued`, `StepCompleted`, `ApprovalRequested`, `ActionBlocked`, `RunFinished`; verificar com teste de integração ponta a ponta no quadro
- [ ] 4.2 Ações aprovar/rejeitar expostas na tarefa e `TriggerAutomationFromTaskCommand` com variáveis `tarefa.*`; verificar com teste de integração
- [ ] 4.3 Reprocessamento de entregas faltantes no `StartupRecoveryJob`; verificar simulando queda entre fim da execução e entrega
- [ ] 4.4 Migration `AddResultDelivery`; verificar em SQLite real
