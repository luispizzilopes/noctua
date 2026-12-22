## Context

`add-automation-authoring` guarda e valida os gatilhos; `add-run-engine` admite execuções (`RunAdmissionService`) e já tem o `SchedulerJob` de 30 s; `add-cascade-flow` traz os avaliadores de condição. Ver `docs/02 - Regras de negócio/Gatilhos e agendamentos.md`.

## Goals / Non-Goals

**Goals:** cálculo de ocorrências correto e testável com `FakeClock`, disparo sem duplicação, perdas e encadeamento.

**Non-Goals:** linguagem natural das próximas ocorrências ("amanhã às 01:00") — formatação fica no frontend a partir das datas devolvidas; gatilhos externos (fora de escopo); orçamento (`add-usage-and-retention`).

## Decisions

- **`ScheduleCalculator.Occurrences(schedule, tz, from, to)`** puro: intervalo e horários fixos implementados à mão sobre `TimeZoneInfo`; cron via `Cronos` (`CronExpression.GetOccurrences(from, to, tz)`), que já trata horário de verão como especificado. Intervalo ancorado no início da vigência (ou criação do gatilho) para ser determinístico.
- **Estado por gatilho**: `LastEvaluatedAt` (até onde já se olhou) e `LastFiredAt`, `FireCount`, `ConsecutiveMisses`. Cada tick calcula ocorrências em `(LastEvaluatedAt, agora]`; ocorrências com mais de 2 min de atraso são "perdidas" e passam pela política; as demais disparam normalmente. Avança `LastEvaluatedAt` na mesma transação da admissão → sem disparo duplicado mesmo com reinício.
- **Tolerância de 2 min** separa "tick atrasado" de "máquina desligada"; o processo em repouso no macOS acorda com o tick atrasado e cai na regra de perdidas corretamente.
- **Encadeamento**: EventHandler de `RunFinished` consulta automações com `ChainedTrigger.SourceAutomationId`; a condição usa `IConditionEvaluator` com um `StepOutput` sintético do resultado final; o resultado da origem é passado como variáveis `origem.*` no `Run` admitido.
- **Ordem no tick**: primeiro `WakeWaitingRunsCommand`, depois `EnqueueDueRunsCommand` — execuções em espera não perdem a vez para novas.

## Risks / Trade-offs

- [Primeira avaliação após instalação geraria "perdidas" desde a criação do gatilho] → `LastEvaluatedAt` inicializa na ativação da automação.
- [Gatilhos muito frequentes × muitas automações] → volume de uma pessoa; cálculo em memória por tick.

## Migration Plan

Migration `AddTriggerState` adiciona colunas de estado a `Triggers` e `IsLate`, `ScheduledAt`, `OriginRunId` a `Runs` quando ainda não existirem.
