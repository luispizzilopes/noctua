## Context

O motor já avança a execução **uma etapa por vez pela fila** (ADR-06) e já sabe estacionar uma execução em "Aguardando" com horário de retomada (atraso entre etapas, RN-S07); um job devolve à fila, em até 30 s, o que venceu. O polling reaproveita esse mecanismo: cada consulta é uma passagem pela fila, e entre duas passagens a execução fica estacionada, sem vaga. Motivação em `proposal.md`; requisitos em `specs/http-polling-step`.

Dependências: `add-http-sync-step` (`HttpRequestBuilder`, `IHttpStepClient`, `IDestinationGuard`, `HttpFailureClassifier`, mascaramento, retorno) e `add-typed-step-outputs` (schema do retorno). Nada disso é redefinido aqui.

## Goals / Non-Goals

**Goals:** consultar até concluir sem prender vaga nem processo; sobreviver a reinício; nunca reenviar a requisição inicial; histórico limitado e mascarado; uma consulta por vez por espera.

**Non-Goals:** callback; polling com condição em linguagem natural; consultas em paralelo; polling combinado com callback; timer em memória.

## Decisions

**1. Cada consulta é uma passagem da etapa pela fila.** Um novo `ActionType.HttpPolling` tem um passo `PollHttpStep`, primeiro da cadeia para o tipo (como `SendEmailStep` e `SendHttpStep`). Uma passagem faz **uma** de duas coisas, conforme a fase persistida no `StepRun`:
- fase `Inicial`: envia a requisição inicial (se houver), guarda a resposta mascarada (até 64 KB) e passa a `Consultando`;
- fase `Consultando`: envia **uma** consulta, avalia e devolve um desfecho.

Desfechos: `Concluída` (sucesso), `Falha` (condição de falha, 4xx, configuração, falhas consecutivas estouradas), `Expirada`/`SemResposta` (prazo ou máximo) ou **`Esperar(próximaConsulta)`**, que é um desfecho novo do pipeline: persiste o estado e estaciona a execução em Aguardando. Alternativa descartada: um loop dentro de uma passagem (`while` com `Task.Delay`), por prender a vaga, quebrar com reinício e furar o tempo máximo da etapa.

**2. Estado da espera no `StepRun`, não no `Run`.** Campos: `PollPhase`, `PollAttempts`, `ConsecutiveFailures`, `PollDeadlineAt`, `NextPollAt`, `LastPollEndedAt`, `InitialResponse` (JSON mascarado) e `PollInFlight`. O `Run` continua com o estado "Aguardando" e uma `WaitReason` (`Delay`, `Approval`, `Polling`) apenas para exibição e para o job escolher o que retomar. Mantê-lo no `StepRun` deixa a repetição por item correta (cada item tem o seu `StepRun`) e a reexecução simples (nova `StepRun`, estado zerado).

**3. `PollEvaluator` puro no Domain.** Recebe a resposta (status, cabeçalhos, corpo), as condições e o estado, e devolve `Decisão` (`Sucesso`, `Falha`, `Continuar`, `Erro`) e o atraso até a próxima consulta (intervalo, backoff e `Retry-After`, com teto). Reutiliza o `FieldConditionEvaluator` de `add-cascade-flow` para as condições, restrito aos operadores sobre status e campo (sem a variante de linguagem natural); condição que não consegue ler o campo é **falsa**, não erro. Testável por tabela sem I/O.

**4. Agendamento: job próprio com tick de 5 s.** O job existente de retomada garante 30 s, grosso para um intervalo mínimo de 5 s. Um `PollDueJob` (BackgroundService, sem regra) consulta `Run` em Aguardando com `WaitReason = Polling` e `NextPollAt <= agora`, e envia `ResumePollCommand` por execução, que devolve a execução à fila. Índice em `(WaitReason, NextPollAt)` mantém a consulta barata em SQLite. Alternativa descartada: reduzir o tick do job de atrasos para 5 s, por aumentar custo para todo mundo por causa de um tipo de etapa.

**5. Consulta única por espera.** `PollInFlight` e a transição `Aguardando → Na fila → Em andamento` são feitos no agregado `Run` com um único `CommitAsync`: `ResumePoll` falha se `PollInFlight` ou se o `Run` não estiver Aguardando por polling. "Consultar agora" usa a mesma transição, mas antes confere `LastPollEndedAt + intervalo mínimo <= agora` e `!PollInFlight`, devolvendo 409 caso contrário. Duas chamadas simultâneas (job e usuário) resolvem pela transição de estado: a segunda encontra o `Run` fora de Aguardando.

**6. Falha de consulta não é nova tentativa da etapa.** `HttpFailureClassifier` (da change base) classifica a consulta; temporária incrementa `ConsecutiveFailures` e agenda a próxima; sucesso de transporte zera. Ao passar de 5, o desfecho é `Falha` **definitiva**, marcada para o motor **não** aplicar RN-E06, porque repetir a etapa reenviaria a inicial. Só falha da fase `Inicial` usa RN-E06. O tempo máximo da etapa (RN-E05) vira timeout **por passagem**; o prazo do polling é o limite do conjunto. O motor já distingue tempo máximo por tentativa; a mudança é só não somar o tempo parado.

**7. Reinício.** Ao subir, o recuperador marca consulta em voo como interrompida (`PollInFlight` limpo, `ConsecutiveFailures + 1`, agenda próxima), e esperas vencidas entram na fila pelo próprio job no primeiro tick. A fase `Inicial` interrompida (reinício no meio da requisição inicial) segue a regra comum de etapa em curso (falha temporária e RN-E06): como a inicial pode ter sido recebida pelo servidor, o design aceita o risco documentado e, para POST, exige a opção de idempotência da change base para repetir; sem ela, a etapa falha em vez de reenviar.

**8. Histórico em tabela própria.** `StepPollAttempt(Id, RunId, StepRunId, Number, StartedAt, DurationMs, HttpStatus, Outcome, Manual, ManualBy, Summary)`, com resumo mascarado de 500 caracteres e sem corpo. Ao gravar a consulta N, a que excede 50 (mantendo a que satisfez a condição) é apagada e o contador `PollAttemptsPruned` do `StepRun` sobe, tudo no mesmo commit. A retenção apaga a tabela junto com os logs (`data-retention`), mantendo o contador. Alternativa descartada: guardar as consultas dentro do JSON do `StepRun`, por crescer sem limite de leitura e inchar toda leitura da execução.

**9. Marcadores.** `{requisicao.*}` é resolvido pelo `HttpRequestBuilder` a partir de `InitialResponse`, válido só dentro da requisição de consulta; o `ContractChecker` recusa o uso em outro lugar e a referência de etapas seguintes a ele. O retorno da etapa segue os campos de `add-typed-step-outputs`, mais `consultas` e `sem_resposta`.

**10. Tempo real.** Evento SignalR `poll-attempt` (execução, etapa, consulta, próxima prevista) após o commit da consulta; a tela também escuta a mudança de estado. O botão "Consultar agora" usa `POST /api/v1/runs/{id}/steps/{stepRunId}/poll-now`.

**11. Repetição por item.** Cada item tem o próprio `StepRun` e espera; como as repetições são sequenciais (RN-S18), o item N+1 só nasce quando o N conclui. O editor calcula e mostra itens × prazo. A falha de um item segue RN-S20.

**12. RN-H e ADR.** `Etapas HTTP.md` ganha RN-H16 a RN-H28 (tipo, requisição inicial, consulta, condições, intervalo, prazo e limites, falhas, espera agendada e consulta única, histórico, "consultar agora", cancelamento/reexecução, repetição por item, retorno). ADR: "Polling como espera agendada pela fila".

## Risks / Trade-offs

- [Polling agressivo contra o serviço externo] → intervalo mínimo da instância (5 s), backoff, `Retry-After` e máximo de consultas.
- [Muitas esperas simultâneas somam carga de consulta] → cada consulta passa pela fila e respeita o limite de execuções simultâneas; a vaga é por consulta.
- [Tick de 5 s e SQLite] → consulta indexada e `PollDueJob` só envia commands; sem esperas, a consulta devolve zero linhas.
- [Resposta inicial grande no `StepRun`] → guarda-se só o que cabe em 64 KB mascarado; acima disso o corpo é truncado e marcado, e uma consulta que dependa de campo perdido falha com erro de configuração claro. A prévia da requisição inicial avisa quando a resposta passa do limite.
- [Reinício durante a requisição inicial] → ver decisão 7; mitigado pela chave de idempotência da change base.
- [Condição sempre falsa por campo mal escrito consome o prazo inteiro] → ao salvar, `ContractChecker` valida o caminho contra o schema declarado; na execução, o resultado "sem decisão" aparece no histórico e na tela.
- [Tela e histórico mostram dados do serviço externo] → resumo mascarado de 500 caracteres, sem corpo bruto.

## Migration Plan

Migration `AddHttpPollingToSteps`: colunas de espera em `StepRuns` (`PollPhase`, `PollAttempts`, `ConsecutiveFailures`, `PollDeadlineAt`, `NextPollAt`, `LastPollEndedAt`, `InitialResponse`, `PollInFlight`, `PollAttemptsPruned`), `WaitReason` em `Runs`, coluna `Polling` (JSON) na etapa e a tabela `StepPollAttempt`, com o índice do job. Valores novos aceitam nulo; execuções antigas ficam como estão. Rollback: remover as colunas é seguro sem execuções em polling; com elas, cancelá-las antes. O formato de exportação ganha `definition.steps[].polling`, e a versão do formato sobe um número menor.

## Open Questions

- Os padrões (30 s, 1 h, 200 consultas) valem para a instância toda ou cada automação pode mudá-los dentro dos máximos? Assumido: padrões da instância, valores por etapa dentro dos limites; muda só onde a UI mostra os padrões.
- O `WaitReason` pode virar enum do `Run` para o filtro do histórico por "aguardando consulta"? Fica para depois; não altera specs nem tasks.
