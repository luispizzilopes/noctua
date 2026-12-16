## Why

Uma execução pode durar horas (aprovação, "começar às 02:00"), o processo pode reiniciar no meio e o usuário pode cancelar a qualquer momento (ADR-06). O Noctua precisa de uma máquina de estados persistida para a execução, uma fila com limite de concorrência e um worker que avance cada execução um passo por vez, protegendo o limite de uso da conta e os espaços de trabalho (RN-L01 a RN-L03, RN-L08).

## What Changes

- Agregado `Run` com todos os estados de [[Execuções e retorno]] e transições só por métodos de domínio; entidade `StepRun` por etapa executada; vínculo com a versão da automação usada (RN-A08, RN-A09).
- Admissão de execuções com a política de sobreposição (pular, enfileirar, cancelar a anterior — RN-G08, RN-G09).
- Fila (`IRunQueue`) ordenada por prioridade e horário previsto (RN-L01, RN-L03), reconstruída do banco ao iniciar; worker com limite de execuções simultâneas e trava de escrita por espaço de trabalho (RN-L02).
- `AdvanceRun` executando **um** passo por vez através de `IStepExecutor` (implementado em `add-step-execution`) e de `INextStepResolver` (versão linear aqui; completa em `add-cascade-flow`).
- Execução manual "Executar agora" com valores de variáveis e execução de teste em Rascunho (RN-A06).
- Cancelamento a qualquer momento (RN-E04) e escolha ao pausar a automação: deixar terminar ou cancelar (RN-A07).
- Reexecução do início ou a partir da etapa que falhou, reaproveitando saídas (RN-E08).
- Suspensão por 5 falhas seguidas (RN-E07).
- Recuperação ao iniciar: execuções interrompidas viram falha temporária sujeita a nova tentativa (RN-L08).
- Histórico com filtros (RN-E09, RN-E10) e eventos `RunStateChanged` e `QueueStatusChanged` no hub.

## Capabilities

### New Capabilities
- `run-execution`: ciclo de vida de uma execução, fila, concorrência, cancelamento, reexecução, recuperação e histórico.

### Modified Capabilities
(nenhuma)

## Impact

- Domain: módulo `Execution` (`Run`, `StepRun`, `RunState`, `RunErrors`, eventos `RunQueued`, `RunStarted`, `StepCompleted`, `RunFinished`, `AutomationFailureThresholdReached`).
- Application: commands AdvanceRun, RunNow, RunTest, CancelRun, RerunRun, RecoverInterruptedRuns, WakeWaitingRuns; queries ListRuns, GetRun.
- Infrastructure: `ChannelRunQueue`, `InMemoryWorkspaceLock`.
- BackgroundJobs: `RunWorkerJob`, `StartupRecoveryJob`, `SchedulerJob` (tick de 30 s, começando por acordar execuções em espera).
- API: `RunController`. Migration `AddRuns`. Depende de `add-automation-authoring`.
