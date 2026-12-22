## Context

ADR-06 define o `Run` como máquina de estados persistida avançada por `AdvanceRunCommand`. Ver `docs/06 - Arquitetura/Motor de Execução.md`. Esta mudança entrega o esqueleto do motor; a execução real de uma etapa (`add-step-execution`) e a decisão completa de próximo passo (`add-cascade-flow`) entram por interfaces.

## Goals / Non-Goals

**Goals:** máquina de estados completa e testada, fila/worker confiáveis, admissão, cancelamento, reexecução, recuperação, histórico.

**Non-Goals:** rodar o Claude, permissões, log ao vivo, tentativas por falha temporária e limite de uso (`add-step-execution`); condições, ramificações, repetição, atrasos e aprovações (`add-cascade-flow`); gatilhos automáticos e execuções perdidas (`add-trigger-scheduling`); tarefas no destino (`add-result-delivery`); orçamento (`add-usage-and-retention`).

## Decisions

- **Contratos de extensão**:
  - `IStepExecutor.ExecuteAsync(StepExecutionRequest, ct) → StepOutcome` — implementação provisória `NotImplementedStepExecutor` que falha com erro de configuração; testes usam `FakeStepExecutor`.
  - `INextStepResolver.Resolve(definition, run) → NextAction` (`RunStep`, `Wait(until)`, `RequestApproval`, `Finish(state, motivo)`) — implementação `LinearNextStepResolver` (segue a única saída sem condição; sem saída → Concluída).
- **`Run` como agregado com `StepRun` filhos**; `StepRun { StepId, ItemIndex?, Attempt, State, StartedAt, FinishedAt, Output?, Failure? }`. Saídas guardadas como JSON no banco (resumo e campos) — o log completo vai para arquivo em `add-step-execution`.
- **`RunAdmissionService`** (Application) chamado por toda origem de execução (manual, teste, gatilhos, encadeado, reexecução): carrega a versão, aplica sobreposição e devolve o `Run` criado. Ponto único onde `add-usage-and-retention` adiciona o orçamento.
- **Fila `ChannelRunQueue`**: `PriorityQueue<RunId,(prioridade, previsto, sequência)>` protegida por lock + `SemaphoreSlim` de sinalização; `Channel` simples não suporta prioridade. Reconstruída por `StartupRecoveryJob`. Pausa global (`PauseUntil`) já exposta para `add-step-execution`.
- **Worker**: `RunWorkerJob` mantém até N tarefas (`SemaphoreSlim(maxConcurrency)`); ao retirar um `Run`, pergunta ao `IWorkspaceLock` se a próxima etapa escreve num espaço ocupado; se sim, devolve à fila preservando a posição e tenta o próximo. Trava **por etapa** (adquirida antes da etapa, liberada ao fim), não por execução inteira — execuções em espera de aprovação não seguram o espaço. Alteração de N nas configurações é aplicada sem reinício.
- **Cancelamento**: `CancelRunCommand` marca o `Run` (`CancellationRequested`) e sinaliza um `CancellationTokenSource` registrado por `RunId` no `IRunCancellationRegistry`; o executor da etapa propaga até o processo do Claude.
- **E07** num EventHandler de `RunFinished` que consulta as últimas N execuções finais relevantes da automação (consulta simples; sem contador desnormalizado, evitando inconsistência).
- **Reexecução**: novo `Run` com `RerunOf` e `StartFromStepId`; os `StepRun` anteriores bem-sucedidos são copiados como `Reused`.
- **`SchedulerJob`** criado aqui com tick de 30 s enviando `WakeWaitingRunsCommand`; `add-trigger-scheduling` acrescenta `EnqueueDueRunsCommand` ao mesmo tick.

## Risks / Trade-offs

- [Fila em memória perde ordem exata após reinício] → reconstrução ordenada por (prioridade, previsto, criado em) — mesma ordem.
- [Muitas escritas no SQLite por passo] → aceito (ADR-06); transações curtas e WAL.
- [Trava por etapa permite duas execuções intercalarem branches no mesmo repositório] → `add-step-execution` sempre parte da branch base e cria a branch da execução; worktree quando há alterações locais.

## Migration Plan

Migration `AddRuns` cria `Runs` e `StepRuns` com índices por (AutomationId, State) e (State, Priority, ScheduledAt).
