## Context

ADR-05 fixa o uso do `claude` CLI em vez da API. O formato `stream-json` emite uma linha JSON por mensagem (`system/init`, `assistant` com blocos `text`/`tool_use`, `user` com `tool_result`, `result` final com `usage`, `total_cost_usd`, `duration_ms`, `is_error`). Ver `docs/06 - Arquitetura/Integração com Claude Code.md`.

## Goals / Non-Goals

**Goals:** adaptador isolado, totalmente testável com CLI falso; classificação de falhas confiável; status do ambiente.

**Non-Goals:** decidir permissões a partir do tipo de ação (fica em `add-step-execution`); gravar log em arquivo; publicar eventos no SignalR.

## Decisions

- **`System.Diagnostics.Process` com `ArgumentList`** (sem shell) para evitar injeção; stdin fechado; stdout lido linha a linha com `IAsyncEnumerable` via `Channel`; stderr acumulado para a classificação.
- **Instrução por stdin ou argumento?** Por argumento `-p` quando menor que 100 KB; acima disso, por stdin, evitando limite de tamanho de linha de comando.
- **`ClaudeCommandBuilder` (Builder)**: `-p`, `--output-format stream-json`, `--verbose`, `--model`, `--max-turns`, `--allowedTools`, `--disallowedTools`, `--permission-mode` (`default`, ou `acceptEdits` quando escrita liberada), `--mcp-config` com arquivo temporário só com os MCPs liberados e `--strict-mcp-config`, `--append-system-prompt` com o contrato de saída. `--dangerously-skip-permissions` só com flag explícita `Unrestricted`.
- **Ambiente do processo**: herda o ambiente do Noctua (o login do usuário continua funcionando) e adiciona apenas variáveis próprias (`NOCTUA_RUN_ID`). Nenhuma leitura de `~/.claude`.
- **Encerramento da árvore**: `Process.Kill(entireProcessTree: true)`; no macOS/Linux o processo é iniciado em novo grupo para garantir que netos também morram.
- **`ClaudeErrorClassifier` (Strategy por padrão de mensagem)**: tabela de regras (regex sobre `result.subtype`, `is_error`, stderr e código de saída). Regras versionadas em código com testes por fixture; desconhecido → temporária com 1 tentativa extra (conservador).
- **Modelos**: `ListModelsAsync` devolve apelidos conhecidos (`opus`, `sonnet`, `haiku`) mais os modelos já usados com sucesso na instância. `TestModelAsync` roda `-p "responda ok" --max-turns 1 --model X`. Alternativa (lista fixa de IDs) contraria RN-M03.
- **CLI falso**: script `fake-claude` (dotnet tool de teste) que lê `FAKE_CLAUDE_FIXTURE`, reproduz um `.jsonl`, pode dormir (timeout) e sair com código definido. Caminho do binário configurável (`Claude:BinaryPath`).

## Risks / Trade-offs

- [Formato do stream-json muda entre versões do CLI] → parser tolerante, eventos brutos para tipos desconhecidos, versão mínima suportada checada no status.
- [Mensagens de erro do CLI mudam] → classificador com fallback conservador e fixtures atualizáveis.
- [Teste de modelo consome uso da conta] → só sob ação explícita do usuário.

## Open Questions

- Versão mínima do `claude` CLI suportada: definir ao implementar, com base nas opções efetivamente usadas.
