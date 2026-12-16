## 1. Contrato

- [ ] 1.1 Definir `IClaudeCodeRunner`, `ClaudeInvocation`, `ClaudeEvent` (ToolUse, ToolDenied, Text, Result, Usage, Error, Raw), `ClaudeEnvironmentStatus`, `ClaudeFailure` (kind, temporária?, liberação); verificar compilação do Domain

## 2. CLI falso e fixtures

- [ ] 2.1 Criar `fake-claude` e fixtures (sucesso, leitura de arquivos, ferramenta negada, limite de uso, não autenticado, modelo inexistente, linha desconhecida, travado); verificar que o falso reproduz cada fixture

## 3. Adaptador

- [ ] 3.1 `ClaudeCommandBuilder`; verificar com testes de argumentos (sem `--dangerously-skip-permissions` por padrão, MCP estrito, stdin para instrução grande)
- [ ] 3.2 `StreamJsonParser`; verificar com fixtures que cada tipo vira o evento correto e linhas desconhecidas viram `Raw`
- [ ] 3.3 `ClaudeCodeCliRunner.RunAsync` com timeout e cancelamento matando a árvore; verificar com fixture "travado" que nenhum processo filho sobra
- [ ] 3.4 `ClaudeErrorClassifier`; verificar com fixtures de limite (horário de liberação extraído), rede, não autenticado e modelo inexistente

## 4. Ambiente e modelos

- [ ] 4.1 `ClaudeEnvironmentProbe` (binário, versão, forma de acesso por presença de `ANTHROPIC_API_KEY`, checagem); verificar com PATH sem o binário e com o falso
- [ ] 4.2 `ListModelsAsync` e `TestModelAsync`; verificar com fixture de modelo aceito e não aceito
- [ ] 4.3 Ampliar `GetInstanceStatusQuery` com o bloco `claudeCode` e criar `POST /api/v1/instance/claude/test-model`; verificar com teste de integração que nenhuma resposta expõe a chave
