---
tipo: arquitetura
plataforma: backend
tags: [noctua, arquitetura, claude]
---
# Integração com Claude Code

O Noctua **nunca fala com a API da Anthropic diretamente** e nunca toca em credenciais: ele executa o `claude` CLI que o usuário instalou e autenticou. Ver [[Viabilidade e uso da assinatura]] e [[ADR-05 Integração via claude CLI e não via API]].

## Contrato (Domain)
```csharp
// Domain/Interfaces/Services/IClaudeCodeRunner.cs
public interface IClaudeCodeRunner
{
    IAsyncEnumerable<ClaudeEvent> RunAsync(ClaudeInvocation invocation, CancellationToken ct);
    Task<ErrorOr<ClaudeEnvironmentStatus>> GetStatusAsync(CancellationToken ct); // instalado? versão? acesso ok?
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct);           // RN-M03: apelidos da ajuda do CLI instalado
    Task<ErrorOr<ClaudeModelTestResult>> TestModelAsync(string model, CancellationToken ct);
}
```
`ClaudeInvocation` é um value object: diretório de trabalho, instrução renderizada, modelo, esforço, limite de turnos, ferramentas permitidas/negadas, integrações (MCP) liberadas, modo de permissão, "sem restrições", acréscimo ao prompt de sistema (é por onde se pede o formato de retorno) e timeout.

Eventos (`ClaudeEvent`): `ClaudeStarted`, `ClaudeToolUse`, `ClaudeToolDenied`, `ClaudeText`, `ClaudeUsage`, `ClaudeResult`, `ClaudeError` e `ClaudeRaw`. **Falhas não são exceções**: tempo esgotado, cancelamento e erro do Claude Code terminam o stream com um `ClaudeError(ClaudeFailure)`.

## Implementação (Infrastructure/Services/ClaudeCode)
| Classe | Padrão | Papel |
| --- | --- | --- |
| `ClaudeCodeCliRunner` | Adapter | Implementa `IClaudeCodeRunner`: um processo por execução, instrução por stdin, stdout lido linha a linha, `Channel` entre o processo e quem consome |
| `ClaudeCommandBuilder` | Builder | Monta e valida os argumentos: `-p`, `--output-format stream-json`, `--verbose`, `--model`, `--effort`, `--max-turns`, `--allowedTools`, `--disallowedTools`, `--permission-mode acceptEdits`, `--append-system-prompt=`, `--mcp-config`/`--strict-mcp-config` |
| `StreamJsonParser` | — | Converte cada linha JSON em `ClaudeEvent`; o que não conhece vira `ClaudeRaw` |
| `ClaudeErrorClassifier` | Strategy | Classifica falhas em temporária (limite, rede, modelo indisponível), de configuração (RN-E06) ou nenhuma (tempo esgotado, cancelamento) |
| `UsageLimitReleaseParser` | — | Extrai o horário de liberação do limite de uso (epoch ou "resets 3pm") |
| `ClaudeEnvironmentProbe` | — | `--version`, forma de acesso (conta ou `ANTHROPIC_API_KEY`) e `auth status` (só o booleano `loggedIn`), em cache de 30 s (RN-M07) |

## Regras de uso
- Nunca usar `--dangerously-skip-permissions`, exceto no modo "sem restrições" (RN-P04), sempre com selo de alerta (`ClaudeStarted.Unrestricted`).
- **A instrução vai sempre por stdin**, nunca por argumento: ela já traz segredos resolvidos e um argumento apareceria em `ps` (RN-P10). O stdin é sempre fechado, senão o CLI espera.
- Nada que vem de uma automação vira opção do CLI: modelo, regras de ferramenta e nomes de integração são validados antes de montar os argumentos.
- O processo é morto (árvore inteira) no timeout ou cancelamento (RN-E04, RN-E05).
- Sem integração (MCP) liberada, nenhum servidor MCP é carregado (`--strict-mcp-config` com config vazia): sem isso o CLI carrega os conectores da conta claude.ai. Com integrações liberadas valem as regras `mcp__<servidor>`.
- Ferramentas negadas vêm em `result.permission_denials` (e em tempo real, quando o texto do erro é reconhecido) → `ClaudeToolDenied` → "ações bloqueadas" e notificação (RN-P05).
- O retorno estruturado é pedido no prompt de sistema e extraído do evento `Result` (RN-S12, RN-S13).
- Consumo (tokens/custo) vem do evento `Usage` (RN-M06).
- **O resultado de erro vem com `subtype: "success"`**: a falha se identifica por `is_error`, `api_error_status`, `terminal_reason` e pelo campo `error` da mensagem do assistente.
- Os hooks e as configurações do próprio Claude Code do usuário continuam valendo em cada execução (`--bare` desligaria o login por conta).

## Testes
`Tests/Infrastructure` usa um **CLI falso** (`FakeClaude`: um script gerado por teste que reproduz fixtures de stream-json em `Tests/Fixtures/ClaudeCode`), nunca o Claude real. A fábrica dos testes de integração aponta `Claude:BinaryPath` para um binário inexistente, então nem os comandos locais do CLI real rodam em teste.

As fixtures `modelo-inexistente.jsonl` e `ajuda.txt` foram derivadas da saída real do `claude` 2.1.287 (obtida com uma chamada de custo zero: modelo inexistente, que a API recusa antes de gastar tokens). As demais seguem o formato real e a documentação. Para conferir à mão contra a sua versão instalada, repita essa chamada com um modelo inexistente.

## Configuração
`Claude:BinaryPath` (padrão `claude`, procurado no PATH).
