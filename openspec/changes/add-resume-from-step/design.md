## Context

`add-run-engine` guarda cada `StepRun` com sua saída e tem o comando de reexecução (início ou etapa que falhou). `add-cascade-flow` introduz ramos e blocos de repetição, então o "caminho percorrido" deixa de ser uma lista linear. Ver `docs/06 - Arquitetura/Motor de Execução.md`.

## Goals / Non-Goals

**Goals:** retomar de qualquer ponto do caminho real, sem reconsumir uso, com rastreabilidade.

**Non-Goals:** retomar no meio de um bloco de itens, retomar só os itens com falha, mesclar versões mais novas da automação.

## Decisions

- **Caminho percorrido** é derivado dos `StepRun` da execução original, ordenados por início, e não da definição. `GetResumeOptionsQuery` devolve as etapas elegíveis com estado e se estão dentro de um bloco de repetição (nesse caso o ponto de partida é o início do bloco).
- **`Run.CreateResumed(origin, fromStepId, overrides, IClock)`** (fábrica no agregado) copia os `StepRun` anteriores ao ponto de partida como `StepRun` com `Reused = true` e `ReusedFromRunId`, sem passar pela fila do motor. O cursor da nova execução começa em `fromStepId`. Cópia imutável: reaproveitar não duplica logs nem consumo.
- **Mesma versão da automação**: a nova execução fixa a `AutomationVersion` da original; se a definição daquela versão estiver incompleta por exclusão de dados, o pedido é recusado.
- **`ResumeOrigin { RunId, FromStepId, InstructionOverride?, VariableOverrides }`** é um value object persistido no `Run`. Ajustes de instrução são aplicados pelo montador da instrução final (`add-step-execution`) apenas na etapa de partida; variáveis sobrescrevem as da execução original para toda a nova execução.
- **`ResumeRunCommand` substitui o comando de reexecução**: "do início" e "da etapa que falhou" viram `fromStepId = primeira` e `fromStepId = etapa com falha`, mantendo a rota antiga como atalho para não quebrar `add-frontend`.
- **Efeitos externos já feitos** vêm dos artefatos dos `StepRun` reaproveitados (PR, branch, arquivos). `GetResumeOptionsQuery` os lista por etapa para o diálogo de confirmação.
- **Branch de refação**: o gerador de nomes de branch recebe `RedoIndex`, calculado pelo número de execuções retomadas na mesma etapa e item.
- **Estado do repositório**: reaproveitar artefatos não restaura o repositório; a etapa de código parte da branch base atual, e isso é avisado no diálogo.

## Risks / Trade-offs

- [Saídas reaproveitadas ficam velhas se o mundo mudou] → exibir data da saída original no diálogo; o usuário decide.
- [Efeitos externos duplicados (dois PRs)] → lista de efeitos já feitos antes de confirmar e branch com sufixo.
- [Duas retomadas simultâneas da mesma execução] → seguem a política de sobreposição da automação (RN-G08).

## Migration Plan

Migration `AddRunResume` acrescenta `ResumeOrigin` ao `Run` e `Reused`/`ReusedFromRunId` ao `StepRun`; linhas existentes assumem `Reused = false`.
