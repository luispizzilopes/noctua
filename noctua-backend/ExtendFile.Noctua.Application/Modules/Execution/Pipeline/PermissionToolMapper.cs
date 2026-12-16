using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

public sealed record ToolSet(
    IReadOnlyList<string> Allowed,
    IReadOnlyList<string> Denied,
    IReadOnlyList<string> McpServers,
    ClaudePermissionMode PermissionMode);

/// <summary>
/// Traduz as permissões de uma etapa nas ferramentas do Claude Code (tabela do design). Tudo o que não foi liberado e
/// tem nome conhecido vai explicitamente para a lista de negadas; <c>git push</c> e <c>gh pr</c> são sempre negados
/// porque envio e PR são feitos pelo Noctua (RN-P06, RN-P08).
/// </summary>
public static class PermissionToolMapper
{
    public static readonly IReadOnlyList<string> ReadTools = ["Read", "Glob", "Grep", "LS"];
    public static readonly IReadOnlyList<string> WriteTools = ["Write", "Edit", "MultiEdit", "NotebookEdit"];
    public static readonly IReadOnlyList<string> AlwaysDenied = ["Bash(git push:*)", "Bash(gh pr:*)"];

    public static ToolSet Map(PermissionSet permissions)
    {
        var allowed = new List<string>(ReadTools);
        var denied = new List<string>(AlwaysDenied);
        var mode = ClaudePermissionMode.Default;

        if (permissions.WriteFiles)
        {
            allowed.AddRange(WriteTools);
            mode = ClaudePermissionMode.AcceptEdits;
        }
        else
        {
            denied.AddRange(WriteTools);
        }

        if (permissions.DeleteFiles)
            allowed.Add("Bash(rm:*)");
        else
            denied.Add("Bash(rm:*)");

        if (permissions.WebAccess)
        {
            if (permissions.AllowedSites.Count == 0)
            {
                allowed.AddRange(["WebSearch", "WebFetch"]);
            }
            else
            {
                // A busca não tem como ser limitada por site: só a leitura de páginas da lista fica liberada.
                allowed.AddRange(permissions.AllowedSites.Select(site => $"WebFetch(domain:{site})"));
                denied.Add("WebSearch");
            }
        }
        else
        {
            denied.AddRange(["WebSearch", "WebFetch"]);
        }

        if (permissions.CanRunCommands)
            allowed.AddRange(permissions.AllowedCommands.Select(command => $"Bash({command}:*)"));
        else
            denied.Add("Bash");

        return new ToolSet(
            allowed.Distinct(StringComparer.Ordinal).ToList(),
            denied.Distinct(StringComparer.Ordinal).ToList(),
            permissions.AllowedMcpServers,
            mode);
    }
}
