using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetMcpServers;

/// <summary>
/// As integrações (MCP) que o Claude Code da máquina tem, perguntadas ao próprio CLI. Só leitura: o Noctua não abre os
/// arquivos de configuração do Claude nem guarda nada do que volta.
/// </summary>
public partial class GetMcpServersUseCase : IUseCase
{
    private const string ConnectorPrefix = "claude.ai ";

    [GeneratedRegex(@"[^A-Za-z0-9_\-]")]
    private static partial Regex Unsafe();

    private readonly IClaudeCodeRunner _claude;
    private readonly IClock _clock;

    public GetMcpServersUseCase(IClaudeCodeRunner claude, IClock clock)
    {
        _claude = claude;
        _clock = clock;
    }

    public async Task<ErrorOr<McpServersResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var listed = await _claude.ListMcpServersAsync(cancellationToken);
        if (listed.IsError)
            return listed.Errors;

        var servers = listed.Value
            .Select(server => new McpServerResponse(
                server.Name,
                // É assim que o Claude Code nomeia as ferramentas do servidor (mcp__<nome>).
                Unsafe().Replace(server.Name, "_"),
                server.Remote ? "remote" : "local",
                server.Origin,
                server.Name.StartsWith(ConnectorPrefix, StringComparison.OrdinalIgnoreCase),
                server.State switch
                {
                    McpServerState.Connected => "connected",
                    McpServerState.NeedsAuthentication => "needsAuthentication",
                    _ => "failed"
                }))
            .OrderBy(s => s.Connector)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new McpServersResponse(servers, _clock.UtcNow);
    }
}
