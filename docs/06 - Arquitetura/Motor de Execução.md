---
tipo: arquitetura
plataforma: backend
tags: [noctua, arquitetura, backend, execucao]
---
# Motor de Execução

O motor transforma gatilhos em execuções e avança cada execução etapa por etapa. Ele é composto por **jobs finos** que só enviam commands ao MediatR; toda regra fica no agregado `Run` e nos UseCases.

## Peças
| Peça | Camada | Responsabilidade | Regras |
| --- | --- | --- | --- |
| `SchedulerJob` | BackgroundJobs | A cada 30 s, envia `EnqueueDueRunsCommand` | RN-G01 a RN-G04 |
| `EnqueueDueRunsUseCase` | Application | Calcula gatilhos vencidos, aplica sobreposição e orçamento, cria `Run` em `Na fila` | RN-G08, RN-G09, RN-L05 |
| `IRunQueue` (`ChannelRunQueue`) | Infrastructure | Fila em memória (`Channel<RunId>`) reconstruída do banco ao iniciar | RN-L01, RN-L03 |
| `RunWorkerJob` | BackgroundJobs | Consome a fila respeitando limite de concorrência e lock por espaço de trabalho; envia `AdvanceRunCommand` | RN-L01, RN-L02 |
| `AdvanceRunUseCase` | Application | Executa **o próximo passo** da máquina de estados e persiste | RN-S04 a RN-S25 |
| `StepExecutionPipeline` | Application | Prepara e roda uma etapa (ver abaixo) | RN-S01 a RN-S03, RN-S12, RN-S13 |
| `IClaudeCodeRunner` | Domain (interface) / Infrastructure | Roda o CLI e devolve eventos em stream | [[Integração com Claude Code]] |
| `StartupRecoveryJob` | BackgroundJobs | Ao iniciar: execuções perdidas e interrompidas | RN-G05 a RN-G07, RN-L08 |
| `ApprovalExpirationJob` | BackgroundJobs | Expira aprovações e avisa 1 h antes | RN-S09 |
| `NotificationDigestJob` | BackgroundJobs | Fim do horário de silêncio e resumo diário | RN-N08, RN-N12 |
| `RetentionCleanupJob` | BackgroundJobs | Apaga logs > 90 dias e notificações > 30 dias | RN-E11, RN-N05 |

## Máquina de estados do `Run`
Transições só acontecem por métodos do agregado (`Run.Start()`, `Run.WaitUntil()`, `Run.RequestApproval()`, `Run.Complete()`…), que retornam `ErrorOr` quando a transição é inválida.

```mermaid
stateDiagram-v2
    [*] --> Agendada
    Agendada --> NaFila: gatilho venceu
    Agendada --> Pulada: sobreposição = pular
    NaFila --> EmAndamento: vaga + espaço livre
    EmAndamento --> Aguardando: atraso / horário de início
    Aguardando --> NaFila: horário chegou
    EmAndamento --> AguardandoAprovacao: ligação exige aprovação
    AguardandoAprovacao --> NaFila: aprovada
    AguardandoAprovacao --> NaFila: rejeitada → refazer
    AguardandoAprovacao --> Rejeitada: rejeitada → encerrar
    AguardandoAprovacao --> Expirada: prazo
    EmAndamento --> Concluida
    EmAndamento --> ConcluidaSemAcao: condição falsa
    EmAndamento --> ConcluidaComFalhas: opcional/itens falharam
    EmAndamento --> Falhou: tentativas esgotadas
    EmAndamento --> Cancelada
    NaFila --> Cancelada
```

O `Run` **não roda a execução inteira de uma vez**: cada `AdvanceRun` executa um passo e devolve o `Run` à fila (ou o estaciona em espera). Isso permite pausas longas (aprovação, "começar às 02:00"), reinício do processo no meio e cancelamento entre passos.

## Pipeline de uma etapa
Chain of Responsibility; cada passo é uma classe com uma responsabilidade.

1. `ResolveModelProfileStep` — etapa → automação → padrão (RN-M02), reserva (RN-M04)
2. `PrepareWorkspaceStep` — pasta temporária ou repositório; verifica se está limpo e cria branch/worktree `noctua/...` (RN-P03, RN-P06, RN-P07)
3. `RenderInstructionStep` — substitui `{variaveis}`, `{item}`, `{etapas.x.y}`, `{segredos.X}` (RN-A03, RN-S02, RN-P10)
4. `ResolvePermissionsStep` — padrões do tipo de ação + liberações da etapa → `--allowedTools`/`--disallowedTools` (RN-P01 a RN-P05)
5. `InvokeClaudeStep` — chama `IClaudeCodeRunner`, grava o log e publica eventos ao vivo (RN-E01)
6. `ValidateOutputStep` — valida o retorno contra os campos definidos; nova tentativa se inválido (RN-S13)
7. `CollectArtifactsStep` — arquivos alterados, branch, PR, links (RN-S12)

## Decisão do próximo passo
`NextStepResolver` (serviço de domínio) olha o grafo da versão da automação e o resultado da etapa:
- avalia as saídas em ordem com `IConditionEvaluator` (Strategy: status, campo, linguagem natural) — RN-S05, RN-S14, RN-S15;
- abre ou avança uma repetição por item — RN-S17 a RN-S20;
- aplica atraso, horário de início ou aprovação da ligação — RN-S07, RN-S08.

## Polling
A etapa `HttpPolling` tem o passo `PollHttpStep`: cada passagem faz **uma** coisa (requisição inicial ou uma consulta) e devolve o desfecho `Esperar(próximaConsulta)`, que persiste o estado no `StepRun` e estaciona a `Run` em Aguardando com `WaitReason = Polling`, sem vaga. O `PollDueJob` (tick de 5 s, só envia `ResumePollCommand`) devolve à fila as esperas vencidas; "consultar agora" usa a mesma transição atômica. Falha de consulta não passa por RN-E06 (só a inicial); o tempo máximo da etapa vale por consulta. Ver [[ADR-13 Polling como espera agendada pela fila]] e [[Etapas HTTP]] (RN-H16 a RN-H28).

## Falhas
- Erros temporários (limite, rede, modelo) → `Run.ScheduleRetry()` com espera crescente (RN-E06). Limite de uso → `IRunQueue.PauseUntil()` global (RN-L04).
- Erros de configuração → falha imediata.
- 5 falhas seguidas → evento `AutomationFailureThresholdReached` → automação suspensa (RN-E07).
