## 1. Domínio

- [ ] 1.1 Enums `RunState`, `StepRunState`, `TriggerKind`; VOs `RunId`, `StepOutput`, `FailureKind`; `RunErrors`; verificar compilação
- [ ] 1.2 Agregado `Run` com métodos de transição (`Queue`, `Start`, `CompleteStep`, `WaitUntil`, `Finish`, `Cancel`, `Skip`, `MarkInterrupted`) e eventos; verificar com testes cobrindo todas as transições válidas e inválidas do diagrama
- [ ] 1.3 Interfaces `IStepExecutor`, `INextStepResolver`, `IRunQueue`, `IWorkspaceLock`, `IRunCancellationRegistry`, `IRunRepository`; verificar compilação
- [ ] 1.4 `LinearNextStepResolver`; verificar com testes de sequência e de fim do fluxo

## 2. Persistência

- [ ] 2.1 Configurações EF, `RunRepository` e migration `AddRuns` com índices; verificar ida e volta do `Run` com `StepRun`s em SQLite real
- [ ] 2.2 Carregamento da definição pela versão registrada no `Run`; verificar com teste de edição durante execução

## 3. Admissão e fila

- [ ] 3.1 `RunAdmissionService` com políticas pular/enfileirar/cancelar a anterior; verificar com testes de Application para cada política
- [ ] 3.2 `ChannelRunQueue` com prioridade, posição preservada e `PauseUntil`; verificar com testes de ordenação
- [ ] 3.3 `InMemoryWorkspaceLock`; verificar com teste de duas execuções no mesmo espaço

## 4. Avanço e worker

- [ ] 4.1 `AdvanceRunCommand`/`UseCase` executando um passo via `IStepExecutor` e decidindo via `INextStepResolver`; verificar com `FakeStepExecutor` num fluxo de duas etapas
- [ ] 4.2 `RunWorkerJob` com limite de concorrência dinâmico e trava por espaço; verificar com teste de integração (limite 2, terceira espera; mesmo espaço espera com vaga)
- [ ] 4.3 `SchedulerJob` (30 s) com `WakeWaitingRunsCommand`; verificar com `FakeClock` que execução em espera volta à fila

## 5. Ações do usuário

- [ ] 5.1 `RunNowCommand` (variáveis sobrescritas) e `RunTestCommand` (rascunho válido sem gatilhos, marcado como teste); verificar com testes de integração
- [ ] 5.2 `CancelRunCommand` com `IRunCancellationRegistry` e lista de alterações parciais; verificar que o `FakeStepExecutor` recebe o cancelamento
- [ ] 5.3 Escolha ao pausar (`PauseAutomationCommand` com `cancelRunning`); verificar ambos os caminhos
- [ ] 5.4 `RerunRunCommand` do início ou da etapa que falhou com reaproveitamento; verificar que a etapa reaproveitada não chama o executor

## 6. Regras automáticas

- [ ] 6.1 EventHandler de E07 (falhas seguidas → Suspensa por erro, ignorando teste/Rejeitada/Cancelada/Expirada/Pulada); verificar com teste de cinco falhas e com reset por sucesso
- [ ] 6.2 `StartupRecoveryJob` com `RecoverInterruptedRunsCommand`; verificar com teste de integração simulando reinício

## 7. Consultas, API e tempo real

- [ ] 7.1 `ListRunsQuery` (filtros automação, estado, período, etiqueta) e `GetRunQuery`; verificar paginação e filtros
- [ ] 7.2 `RunController` (run-now, test, cancel, rerun, list, get); verificar no Swagger
- [ ] 7.3 Eventos `RunStateChanged` e `QueueStatusChanged` no hub e bloco `queue` no status da instância; verificar com cliente SignalR de teste
