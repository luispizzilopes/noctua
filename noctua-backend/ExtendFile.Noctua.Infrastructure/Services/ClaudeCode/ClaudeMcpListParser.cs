using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>
/// Lê a saída de <c>claude mcp list</c> (<c>nome: destino - ✔ Connected</c>). Do destino guarda só o host (servidor remoto) ou o
/// nome do programa (local): argumentos e cabeçalhos podem ter chaves e são descartados aqui.
/// </summary>
public static partial class ClaudeMcpListParser
{
    // O destino pode ter " - " (argumentos); o guloso leva até o último, onde começa o estado.
    [GeneratedRegex(@"^(?<name>\S.*?): (?<target>.+) - (?<state>\S.*)$")]
    private static partial Regex Line();

    public static IReadOnlyList<McpServerInfo> Parse(string output)
    {
        var servers = new List<McpServerInfo>();
        foreach (var raw in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = Line().Match(raw);
            if (!match.Success)
                continue;

            var target = match.Groups["target"].Value.Trim();
            var (remote, origin) = Describe(target);
            servers.Add(new McpServerInfo(match.Groups["name"].Value, remote, origin, ParseState(match.Groups["state"].Value)));
        }

        return servers;
    }

    private static (bool Remote, string Origin) Describe(string target)
    {
        var first = target.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries)[0];
        if (Uri.TryCreate(first, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return (true, uri.Host);

        return (false, Path.GetFileName(first.Replace('\\', '/').TrimEnd('/')) is { Length: > 0 } file ? file : first);
    }

    private static McpServerState ParseState(string text)
    {
        if (text.Contains("authentication", StringComparison.OrdinalIgnoreCase) || text.Contains("authenticate", StringComparison.OrdinalIgnoreCase))
            return McpServerState.NeedsAuthentication;
        return text.Contains("Connected", StringComparison.OrdinalIgnoreCase) && !text.Contains("Failed", StringComparison.OrdinalIgnoreCase)
            ? McpServerState.Connected
            : McpServerState.Failed;
    }
}
