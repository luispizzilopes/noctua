## Context

`add-run-engine` define `INextStepResolver` e `NextAction`; `add-step-execution` entrega `StepOutcome` com campos validados. Aqui o resolvedor linear é substituído pelo completo. Ver `docs/06 - Arquitetura/Motor de Execução.md` (Decisão do próximo passo).

## Goals / Non-Goals

**Goals:** resolução determinística e testável sem I/O (exceto linguagem natural), aprovações completas, repetição sequencial.

**Non-Goals:** etapas ou itens em paralelo (fora de escopo), tarefas com botões de aprovação (`add-result-delivery`), notificações (`add-notifications` consome os eventos).

## Decisions

- **`NextStepResolver` como serviço de domínio puro** que recebe a definição da versão, o `Run` e um mapa de resultados de condições já avaliadas. Condições em linguagem natural são avaliadas **antes**, na Application, por `IConditionEvaluator` (Strategy: `StatusConditionEvaluator`, `FieldConditionEvaluator`, `NaturalLanguageConditionEvaluator`), e o resultado entra no `Run` como `ConditionEvaluation` persistida — reexecuções e reinícios não reavaliam.
- **Avaliação preguiçosa**: avaliar em ordem e parar na primeira verdadeira, evitando chamadas desnecessárias ao Claude.
- **Linguagem natural**: invocação com `--max-turns 1`, nenhuma ferramenta, perfil padrão da instância, instrução fixa pedindo `SIM` ou `NAO`; consumo registrado como parte da etapa de origem.
- **Repetição**: `ItemRun { Index, Value, State, StepRuns }` no `Run`. O cursor da execução é `(StepId, ItemIndex?)`. O bloco termina na etapa marcada como fim do bloco; a etapa seguinte recebe `{etapas.<chave>.itens}` com a lista de resultados.
- **Aprovação**: entidade `Approval { StepRunId, RequestedAt, ExpiresAt, WarnedAt?, Decision?, Comment?, EditedOutput?, RedoCount }`. Aprovar com edição cria nova versão da saída (`StepOutputVersion`) em vez de sobrescrever.
- **Refazer**: reenfileira a mesma etapa com `Attempt` de refação, instrução acrescida de "Saída anterior" e "Comentário do revisor"; `RedoCount` limitado pelo padrão da instância (RN-S25).
- **`ApprovalExpirationJob`** a cada 1 min envia `ExpireApprovalsCommand`, que expira vencidas e emite `ApprovalExpiringSoon` para as que estão a ≤ 1 h e ainda não avisadas.
- **Horário de início** calculado com `TimeZoneInfo` do fuso da automação, comparando com o horário de término da etapa no mesmo dia local.

## Risks / Trade-offs

- [Condição em linguagem natural consome uso e pode variar] → resultado persistido; resposta ambígua vira falso com motivo.
- [Execução com muitos itens fica longa] → limite de itens (padrão 5) e sequencial por decisão de produto.

## Migration Plan

Migration `AddCascadeFlow` cria `Approvals`, `ItemRuns`, `StepOutputVersions`, `ConditionEvaluations`.
