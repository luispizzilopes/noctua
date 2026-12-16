## 1. Base do pipeline

- [x] 1.1 `StepExecutionContext`, `IStepPipelineStep`, `StepExecutionPipeline` implementando `IStepExecutor` (substitui o provisório); verificar com teste de ordem dos passos e parada no primeiro erro
- [x] 1.2 `ResolveModelProfileStep` usando `ModelProfileResolver`; verificar com testes de precedência e reserva

## 2. Espaço de trabalho

- [x] 2.1 Pasta temporária por execução e cópia para `artifacts/` com limpeza no estado final; verificar que a pasta some e o artefato fica
- [x] 2.2 `WorktreeManager` (worktree a partir da branch base, nome de branch com sufixos de item e colisão) e checagem de alterações locais com as duas políticas; verificar em repositório git temporário que a cópia do usuário não muda

## 3. Instrução e permissões

- [x] 3.1 `InstructionRenderer` (variáveis, `{item}`, `{etapas.x.y}`, `{execucao.*}` no fuso, `{segredos.X}`) e anexo de arquivos de contexto; verificar com testes de referência inexistente (erro de configuração) e limite de 100 KB
- [x] 3.2 `PermissionToolMapper` conforme a tabela do design, incluindo sites, comandos e MCPs; verificar com testes por permissão e que `git push`/`gh pr` são sempre negados

## 4. Invocação, log e retorno

- [x] 4.1 `InvokeClaudeStep` com tempo máximo da etapa, cancelamento e coleta de ações bloqueadas; verificar com fixtures de ferramenta negada e travamento
- [x] 4.2 `FileRunLogStore` com mascaramento e `RunLogAppended` em lote; verificar que o arquivo não contém segredo e que o cliente SignalR recebe eventos
- [x] 4.3 `ValidateOutputStep` (bloco `noctua-result`, tipos e faixas, resumo de 280 caracteres, até 2 correções via `--resume`); verificar com fixtures de retorno válido, fora da faixa e ausente
- [x] 4.4 `CollectArtifactsStep` (arquivos, links, branch) e push + PR pelo Noctua com proteção da branch base; verificar com repositório temporário e `gh` falso

## 5. Falhas

- [x] 5.1 Tradução de `ClaudeFailure` em `StepOutcome` e backoff 1/2/4/8… até 30 min no `Run`; verificar com `FakeClock` e fixture de rede
- [x] 5.2 Limite de uso → `PauseUntil` global + evento `UsageLimitReached`; verificar que nenhuma execução começa antes da liberação
- [x] 5.3 Selo de execução sem restrições e registro de modelo efetivo, troca e consumo no `StepRun`; verificar com teste de integração

## 6. API e ponta a ponta

- [x] 6.1 `GetRunLogQuery` paginado e endpoint `GET /runs/{id}/log`; verificar com teste de integração
- [x] 6.2 Teste de integração "Pesquisa → Plano → PR" linear com CLI falso, repositório temporário e `gh` falso; verificar branch, PR, artefatos, log e consumo
