---
tipo: adr
numero: 13
status: aceita
tags: [adr]
---
# ADR-13 — Polling como espera agendada pela fila

> [!info] Status: aceita

## Contexto
APIs de trabalho longo respondem com um identificador e informam o fim em um endpoint de status. Esperar dentro de uma passagem da etapa (`while` com `Task.Delay`) prenderia a vaga de concorrência, quebraria com reinício e furaria o tempo máximo da etapa.

## Decisão
- Novo `ActionType.HttpPolling` com o passo `PollHttpStep`. Cada **consulta é uma passagem pela fila** (ADR-06); a fase (`Inicial` ou `Consultando`) fica no `StepRun`.
- Novo desfecho do pipeline, `Esperar(próximaConsulta)`: persiste o estado e estaciona a execução em Aguardando (`WaitReason = Polling`), sem vaga.
- `PollEvaluator` puro no Domain decide sucesso/falha/continuar e o atraso (intervalo, backoff, `Retry-After`).
- `PollDueJob` próprio, com tick de 5 s, só envia `ResumePollCommand`. Reduzir o tick do job de atrasos (30 s) foi descartado por custar a todos por causa de um tipo de etapa.
- Uma consulta por espera: `PollInFlight` e a transição Aguardando → Na fila são atômicas no `Run`; "consultar agora" usa a mesma transição.
- Falha de consulta **não** passa por RN-E06 (repetir a etapa reenviaria a inicial); o limite de falhas consecutivas é a política de repetição. Só a inicial segue RN-E06.
- Histórico em tabela própria `StepPollAttempt` (50 últimas + a de sucesso, contador no `StepRun`), com resumo mascarado e sem corpo.

## Consequências
- Sem timer em memória: reinício retoma a espera; nenhuma porta de entrada.
- Esperas simultâneas competem pela fila a cada consulta.

Relacionado: [[Etapas HTTP]] (RN-H16 a RN-H28), [[Motor de Execução]], [[ADR-06 Execução avançada passo a passo pela fila]], [[ADR-12 Etapa HTTP sem LLM e política de destino]].
