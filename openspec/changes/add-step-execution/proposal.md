## Why

O motor (`add-run-engine`) sabe quando rodar uma etapa, mas ainda não sabe **como**: preparar o espaço de trabalho, montar a instrução com variáveis e segredos, traduzir permissões em ferramentas liberadas, chamar o Claude Code, acompanhar ao vivo, validar o retorno estruturado, recolher artefatos e lidar com falhas temporárias e limite de uso. É aqui que as garantias de segurança (RN-P01 a RN-P10) passam a valer de fato.

## What Changes

- `StepExecutionPipeline` (implementação de `IStepExecutor`) com os passos: resolver perfil de modelo, preparar espaço de trabalho, renderizar instrução, resolver permissões, invocar o Claude, validar retorno e recolher artefatos.
- Espaço de trabalho: pasta temporária isolada por execução quando a etapa não tem espaço (RN-P03); em repositório, verificação de alterações locais e branch `noctua/<automação>/<data>` criada a partir da branch base, ou worktree isolada (RN-P06, RN-P07).
- Renderização de `{variavel}`, `{item}`, `{etapas.<chave>.<campo>}`, `{execucao.data}` e `{segredos.NOME}` (RN-A03, RN-S02, RN-P10), e anexo dos arquivos de contexto (RN-S03).
- Tradução das permissões da etapa em ferramentas permitidas e negadas; ações negadas registradas como "ações bloqueadas" (RN-P05); modo sem restrições com selo (RN-P04).
- Envio da branch e abertura de PR feitos pelo próprio Noctua, nunca para a branch base e sem merge (RN-P06, RN-P08).
- Retorno padronizado (status, resumo até 280 caracteres, conteúdo, artefatos, campos) e validação dos campos definidos com novas tentativas de formato (RN-S12, RN-S13).
- Log completo em `~/.noctua/logs/<runId>.jsonl` com segredos mascarados e transmissão ao vivo (RN-E01, RN-E09).
- Tempo máximo (RN-E05), novas tentativas com espera crescente para falhas temporárias (RN-E06), pausa global da fila no limite de uso (RN-L04), modelo reserva e registro de consumo por etapa (RN-M04 a RN-M06).

## Capabilities

### New Capabilities
- `step-execution`: execução segura de uma etapa pelo Claude Code, do preparo do espaço ao retorno validado, com log ao vivo e tratamento de falhas.

### Modified Capabilities
(nenhuma — `run-execution` já prevê a etapa como unidade de avanço; esta mudança apenas fornece a implementação real.)

## Impact

- Application: `Services/Execution/Pipeline/*`, `Templating/InstructionRenderer`, `ActionTypes` (mapa de permissões → ferramentas).
- Infrastructure: `FileRunLogStore`, `WorktreeManager`, `GhCliService`, pasta `artifacts/` em `NoctuaPaths`.
- API: `GET /runs/{id}/log` (paginado) e evento `RunLogAppended` no hub.
- Depende de `add-run-engine`, `add-claude-code-runner`, `add-workspaces-and-secrets`, `add-model-profiles`.
