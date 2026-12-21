using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Lista de integrações (MCP) lida do <c>claude mcp list</c>, sem vazar argumentos nem cabeçalhos.</summary>
public class ClaudeMcpListParserTests
{
    [Fact]
    public void Le_remotos_locais_e_estados_guardando_so_host_e_programa()
    {
        const string output = """
            Checking MCP server health…

            claude.ai Kerdos API: https://api.kerdos.com.br/mcp - ✔ Connected
            github: https://api.githubcopilot.com/mcp/ (HTTP) - ✗ Failed to connect
            drive: https://drivemcp.googleapis.com/mcp/v1 - ⚠ Needs authentication
            filesystem: /usr/local/bin/npx -y server --token=SEGREDO - x - ✔ Connected
            """;

        var servers = ClaudeMcpListParser.Parse(output);

        Assert.Equal(4, servers.Count);
        Assert.Equal(new McpServerInfo("claude.ai Kerdos API", true, "api.kerdos.com.br", McpServerState.Connected), servers[0]);
        Assert.Equal(McpServerState.Failed, servers[1].State);
        Assert.Equal(McpServerState.NeedsAuthentication, servers[2].State);
        Assert.Equal(new McpServerInfo("filesystem", false, "npx", McpServerState.Connected), servers[3]);
        Assert.DoesNotContain(servers, s => s.Origin.Contains("SEGREDO"));
    }

    [Fact]
    public void Saida_sem_integracoes_volta_vazia()
        => Assert.Empty(ClaudeMcpListParser.Parse("No MCP servers configured. Use `claude mcp add` to add a server."));
}
