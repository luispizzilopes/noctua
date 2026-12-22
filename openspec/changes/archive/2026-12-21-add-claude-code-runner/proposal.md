## Why

O Noctua orquestra e o Claude Code executa (princípio 3). Toda etapa depende de iniciar o `claude` CLI que o usuário instalou e autenticou, acompanhar o que ele faz em tempo real, interromper no tempo máximo e entender o retorno, sem nunca tocar em credenciais (ADR-05, princípio 2). Isolar isso num adaptador testável é pré-requisito para perfis de modelo e para o motor de execução.

## What Changes

- Contrato `IClaudeCodeRunner` no Domain (`RunAsync` em stream, `GetStatusAsync`, `ListModelsAsync`) e value objects `ClaudeInvocation`, `ClaudeEvent`, `ClaudeEnvironmentStatus`.
- Adaptador `ClaudeCodeCliRunner` que executa `claude -p --output-format stream-json --verbose` com modelo, esforço, limite de turnos, ferramentas permitidas e negadas, MCPs liberados e schema de saída.
- `StreamJsonParser` convertendo cada linha em `ToolUse`, `ToolDenied`, `Text`, `Result`, `Usage` e `Error`.
- `ClaudeErrorClassifier` separando falhas temporárias (limite de uso com horário de liberação, rede, modelo indisponível) de falhas de configuração (RN-E06, RN-L04).
- Encerramento da árvore inteira de processos em timeout ou cancelamento (RN-E04, RN-E05).
- `ClaudeEnvironmentProbe`: binário encontrado, versão, forma de acesso (conta do Claude Code ou chave de API, só pela presença de `ANTHROPIC_API_KEY`) e se está funcionando (RN-M07), exposto no status da instância.
- Teste de modelo sob demanda (`TestModelAsync`) e apelidos de modelo lidos da ajuda do CLI instalado (RN-M03).
- CLI falso com fixtures de stream-json para todos os testes.

## Capabilities

### New Capabilities
- `claude-code-integration`: como o Noctua invoca o Claude Code, acompanha eventos, classifica falhas e reporta o ambiente, sem tocar em credenciais.

### Modified Capabilities
(nenhuma)

## Impact

- Domain: `Interfaces/Services/IClaudeCodeRunner`; Infrastructure: `Services/ClaudeCode/*`.
- `GET /api/v1/instance/status` passa a incluir o bloco `claudeCode`; novo `POST /api/v1/instance/claude/test-model`.
- Tests: `Tests/Infrastructure/ClaudeCode` com `fake-claude` e fixtures.
- Depende de `add-local-instance-access`.
