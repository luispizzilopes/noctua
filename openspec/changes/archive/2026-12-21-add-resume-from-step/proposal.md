## Why

A reexecução atual (RN-E08, `add-run-engine`) só aceita "do início" ou "a partir da etapa que falhou". Na prática o usuário também quer refazer uma etapa que terminou com sucesso mas deu um resultado ruim (ex.: um Plano fraco depois de uma Pesquisa boa), ou retomar uma execução Cancelada, Rejeitada ou Expirada, sem repetir a pesquisa e sem gastar o limite de uso da assinatura de novo.

## What Changes

- Reexecutar **a partir de qualquer etapa** que a execução original percorreu, em qualquer estado final (incluindo Concluída, Cancelada, Rejeitada, Expirada e Concluída com falhas).
- As saídas das etapas anteriores do caminho original são reaproveitadas como "reutilizadas", sem chamar o Claude e sem consumo.
- Ajustes **só para a nova execução**: instrução da etapa de partida e valores de variáveis, registrados e sem alterar a automação.
- A nova execução guarda a origem (execução, etapa de partida e ajustes) e mostra, antes de confirmar, o que já aconteceu fora do Noctua nas etapas reaproveitadas (PRs abertos, arquivos alterados).
- Em etapas de código, a nova tentativa usa branch com sufixo de refação para não colidir com a anterior.

## Capabilities

### New Capabilities
- `run-resume-from-step`: reexecução de uma execução terminada a partir de qualquer etapa do caminho percorrido, com reaproveitamento de saídas e ajustes pontuais.

### Modified Capabilities
(nenhuma; estende `run-execution`, ainda não arquivado, por isso os requisitos entram como `ADDED`)

## Impact

- Regras: amplia RN-E08 e acrescenta RN-E12 a RN-E14 em `docs/02 - Regras de negócio/Execuções e retorno.md`.
- Domain: fábrica `Run.CreateResumed`, `StepRun` com marca `Reused` e `ReusedFromRunId`, `ResumeOrigin` no `Run`.
- Application: `ResumeRunCommand` (substitui o alcance do comando de reexecução atual, que passa a ser um caso particular) e `GetResumeOptionsQuery`.
- API: `POST /runs/{id}/resume` e `GET /runs/{id}/resume-options` em `RunController`.
- Frontend: botão "Reexecutar daqui" em cada etapa do detalhe da execução, com diálogo de ajustes.
- Depende de `add-run-engine`, `add-cascade-flow` e `add-frontend`.

## Premissas

- Em repetição por item, só é possível retomar no início do bloco, nunca no meio dele; retomar apenas os itens que falharam fica para depois.
- A nova execução usa a mesma versão da automação da original (RN-E08), mesmo que exista versão mais nova.
