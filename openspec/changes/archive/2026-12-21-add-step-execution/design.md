## Context

`add-run-engine` chama `IStepExecutor` para cada passo; `add-claude-code-runner` entrega o adaptador do CLI. Esta mudança liga os dois. Ver `docs/06 - Arquitetura/Motor de Execução.md` (pipeline de uma etapa) e `Integração com Claude Code.md`.

## Goals / Non-Goals

**Goals:** pipeline completo, permissões efetivas seguras, log ao vivo, falhas temporárias e limite de uso.

**Non-Goals:** condições, ramificações, repetição, atrasos e aprovações (`add-cascade-flow` — aqui o `{item}` já é renderizado, mas quem cria itens é a cascata); criação de tarefas e notificações (consomem os eventos emitidos aqui).

## Decisions

- **Chain of Responsibility**: `StepExecutionPipeline` com `IStepPipelineStep` ordenados (`ResolveModelProfileStep`, `PrepareWorkspaceStep`, `RenderInstructionStep`, `ResolvePermissionsStep`, `InvokeClaudeStep`, `ValidateOutputStep`, `CollectArtifactsStep`). Cada passo recebe e enriquece um `StepExecutionContext`; qualquer passo pode encerrar com `StepOutcome.Failed(kind)`.
- **Mapa permissões → ferramentas** (`PermissionToolMapper`):
  | Permissão | Ferramentas |
  | --- | --- |
  | Ler | `Read`, `Glob`, `Grep`, `LS` |
  | Criar e alterar | `Write`, `Edit`, `MultiEdit`, `NotebookEdit` + `--permission-mode acceptEdits` |
  | Excluir | `Bash(rm:*)` restrito ao espaço; negado por padrão |
  | Web | `WebSearch`, `WebFetch` (lista de sites via `WebFetch(domain:...)`) |
  | Comandos | `Bash(<comando>:*)` para cada item da lista |
  | MCP | `--mcp-config` só com os servidores liberados + `mcp__<servidor>__*` |
  | Enviar e PR | nenhuma para o Claude (o Noctua faz) — `Bash(git push:*)` e `Bash(gh pr:*)` sempre negados |
  Tudo que não está liberado vai para `--disallowedTools` explícito quando a ferramenta tem nome conhecido.
- **Repositório**: `WorktreeManager` cria worktree em `~/.noctua/worktrees/<runId>[-<item>]` **sempre** a partir da branch base (não só quando há alterações locais). Assim a cópia de trabalho do usuário nunca muda de branch e duas execuções no mesmo repositório nunca disputam checkout. A política RN-P07 "falhar com aviso" é respeitada checando `git status --porcelain` antes. Worktree removida no estado final; a branch fica. Alternativa (checkout direto no repositório do usuário) descartada: mudaria a branch do usuário.
- **Push e PR pelo Noctua**: após a etapa, se há commits novos e a permissão está liberada, `GitCliService.Push(branch)` e `GhCliService.CreatePr(base, branch, título, corpo do resumo)`. Push recusado se `branch == base`.
- **Contrato de retorno**: `--append-system-prompt` com instrução para terminar com bloco ```` ```noctua-result ```` contendo JSON `{status, resumo, conteudo, campos, artefatos}`. `ValidateOutputStep` extrai o último bloco do evento `Result`; sem bloco → usa o texto do resultado como conteúdo e falha só se houver campos obrigatórios. Novas tentativas de formato usam `--resume <sessionId>` com mensagem de correção, para não refazer o trabalho.
- **Contexto**: arquivos de contexto embutidos na instrução (até 100 KB no total; acima disso, falha de configuração).
- **Log**: `FileRunLogStore` grava JSONL append-only por execução; cada linha `{ts, stepRunId, attempt, type, payload}` passa pelo `ISecretMasker`. `RunLogAppended` é publicado em lote a cada 250 ms para não inundar o hub.
- **Falhas temporárias**: o executor devolve `StepOutcome.TemporaryFailure(retryAfter)`; o `Run` decide entre `WaitUntil(now + backoff)` e falha final conforme tentativas. Limite de uso: `IRunQueue.PauseUntil(liberação)` + evento `UsageLimitReached`; a tentativa retorna à fila após a liberação.
- **Artefatos**: arquivos criados/alterados vêm dos eventos `Write/Edit` + `git diff --name-only` em repositórios; cópias de arquivos de pastas temporárias vão para `~/.noctua/artifacts/<runId>/` (novo caminho em `NoctuaPaths`, coberto pela retenção de logs).

## Risks / Trade-offs

- [Padrões de `--allowedTools` do CLI mudam entre versões] → mapa centralizado e coberto por testes com o CLI falso; versão mínima checada no status.
- [Claude pode contornar restrições de diretório via comandos liberados] → comandos só por lista explícita; documentado que liberar comandos amplos (ex.: `bash`) equivale a sem restrições.
- [Worktree sempre ocupa disco] → removida no fim de cada execução.

## Migration Plan

Migration `AddStepExecutionDetails` adiciona a `StepRuns` colunas de modelo efetivo, troca de reserva, consumo, ações bloqueadas, artefatos e `SessionId`.
