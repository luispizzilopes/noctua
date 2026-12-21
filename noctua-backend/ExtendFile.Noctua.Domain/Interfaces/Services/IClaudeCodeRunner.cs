using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// Única porta de saída para o Claude. Executa o <c>claude</c> CLI que o usuário instalou e autenticou;
/// nunca fala com a API da Anthropic e nunca lê credenciais (ADR-05, princípio 2).
/// </summary>
public interface IClaudeCodeRunner
{
    /// <summary>
    /// Executa a invocação e devolve os eventos conforme chegam. Falhas (tempo esgotado, cancelamento, erro do
    /// Claude Code) terminam o stream com um <see cref="ClaudeError"/>; o enumerador não lança por causa delas.
    /// </summary>
    IAsyncEnumerable<ClaudeEvent> RunAsync(ClaudeInvocation invocation, CancellationToken cancellationToken = default);

    /// <summary>Instalado? Versão, forma de acesso e se está pronto (RN-M07).</summary>
    Task<ErrorOr<ClaudeEnvironmentStatus>> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>Apelidos de modelo aceitos pela versão instalada do CLI. Não há lista fixa (RN-M03).</summary>
    Task<IReadOnlyList<string>> ListModelsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Testa um identificador de modelo com uma chamada mínima. Modelo recusado é resultado
    /// (<c>Accepted = false</c>); só erro que impede concluir (limite, rede, CLI ausente) vira erro.
    /// </summary>
    Task<ErrorOr<ClaudeModelTestResult>> TestModelAsync(string model, CancellationToken cancellationToken = default);

    /// <summary>
    /// As integrações (MCP) configuradas no Claude Code, com o estado de cada uma (<c>claude mcp list</c>, que testa a conexão
    /// e por isso pode levar alguns segundos). Erro só quando o CLI não está instalado ou não respondeu.
    /// </summary>
    Task<ErrorOr<IReadOnlyList<McpServerInfo>>> ListMcpServersAsync(CancellationToken cancellationToken = default);
}
