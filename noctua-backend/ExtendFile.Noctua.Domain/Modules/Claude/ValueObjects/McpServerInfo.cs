namespace ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

public enum McpServerState
{
    Connected,
    NeedsAuthentication,
    Failed
}

/// <summary>
/// Uma integração (MCP) que o Claude Code da máquina tem configurada. <paramref name="Origin"/> é só o endereço (host)
/// ou o nome do programa: argumentos e cabeçalhos podem carregar chaves e nunca são lidos adiante.
/// </summary>
/// <param name="Remote">Servidor na internet (HTTP/SSE); falso para o que roda como programa local.</param>
public record McpServerInfo(string Name, bool Remote, string Origin, McpServerState State);
