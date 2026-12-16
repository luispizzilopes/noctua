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
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken ct);           // RN-M03
}
```
`ClaudeInvocation` é um value object: diretório de trabalho, instrução renderizada, modelo, esforço, limite de turnos, ferramentas permitidas/negadas, MCPs liberados, timeout e schema de saída.

## Implementação (Infrastructure/Services/ClaudeCode)
| Classe | Padrão | Papel |
| --- | --- | --- |
| `ClaudeCodeCliRunner` | Adapter | Implementa `IClaudeCodeRunner` iniciando o processo e lendo stdout linha a linha |
| `ClaudeCommandBuilder` | Builder | Monta argumentos: `-p`, `--output-format stream-json`, `--model`, `--max-turns`, `--allowedTools`, `--disallowedTools`, `--permission-mode`, `--mcp-config` |
| `StreamJsonParser` | — | Converte cada linha JSON em `ClaudeEvent` (`ToolUse`, `Text`, `Result`, `Usage`, `Error`) |
| `ClaudeErrorClassifier` | Strategy | Classifica falhas em temporária (limite, rede, modelo indisponível) ou de configuração (RN-E06) |
| `ClaudeEnvironmentProbe` | — | Detecta o binário no PATH e a forma de acesso (conta ou `ANTHROPIC_API_KEY`) só para exibir status (RN-M07) |

## Regras de uso
- Nunca usar `--dangerously-skip-permissions`, exceto no modo "sem restrições" (RN-P04), sempre com selo de alerta.
- O processo é morto (árvore inteira) no timeout ou cancelamento (RN-E04, RN-E05).
- Ferramentas negadas aparecem no stream → `ActionBlocked` no resultado e notificação (RN-P05).
- O retorno estruturado é pedido no final da instrução e extraído do evento `Result` (RN-S12, RN-S13).
- Consumo (tokens/custo) vem do evento `Usage` (RN-M06).

## Testes
`Tests/Infrastructure/ClaudeCode` usa um **CLI falso** (script que reproduz fixtures de stream-json), nunca o Claude real.
