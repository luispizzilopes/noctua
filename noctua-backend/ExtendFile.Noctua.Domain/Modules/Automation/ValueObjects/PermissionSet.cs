using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// Permissões de uma etapa (tabela "Permissões por etapa"). Ler arquivos do espaço de trabalho é sempre liberado;
/// tudo o mais nasce bloqueado, salvo os padrões do tipo de ação.
/// </summary>
/// <param name="WebAccess">Buscar na web e ler páginas.</param>
/// <param name="AllowedSites">Lista opcional de sites; vazia com <paramref name="WebAccess"/> liberado = qualquer site.</param>
/// <param name="AllowedCommands">Comandos permitidos; vazia = executar comandos bloqueado.</param>
/// <param name="AllowedMcpServers">Integrações (MCP) liberadas, por nome do servidor.</param>
/// <param name="PushCode">Enviar código e abrir PR; nunca para a branch principal (RN-P08).</param>
public sealed record PermissionSet(
    bool WriteFiles,
    bool DeleteFiles,
    bool WebAccess,
    IReadOnlyList<string> AllowedSites,
    IReadOnlyList<string> AllowedCommands,
    IReadOnlyList<string> AllowedMcpServers,
    bool PushCode)
{
    public static PermissionSet Blocked { get; } = new(false, false, false, [], [], [], false);

    public bool ReadFiles => true;

    public bool CanRunCommands => AllowedCommands.Count > 0;

    public static ErrorOr<PermissionSet> Create(
        bool writeFiles, bool deleteFiles, bool webAccess,
        IEnumerable<string>? sites, IEnumerable<string>? commands, IEnumerable<string>? mcpServers,
        bool pushCode, string path)
    {
        var errors = new List<Error>();
        var cleanSites = Clean(sites, $"{path}.allowedSites", errors);
        var cleanCommands = Clean(commands, $"{path}.allowedCommands", errors);
        var cleanMcp = Clean(mcpServers, $"{path}.allowedMcpServers", errors);

        if (cleanSites.Count > 0 && !webAccess)
            errors.Add(AutomationErrors.Invalid($"{path}.allowedSites", "A lista de sites só vale com a busca na web liberada."));

        return errors.Count > 0 ? errors : new PermissionSet(writeFiles, deleteFiles, webAccess, cleanSites, cleanCommands, cleanMcp, pushCode);
    }

    private static List<string> Clean(IEnumerable<string>? values, string path, List<Error> errors)
    {
        var clean = (values ?? [])
            .Select(v => v?.Trim() ?? string.Empty)
            .Where(v => v.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (clean.Count > Defaults.MaxListEntries || clean.Any(v => v.Length > Defaults.ListEntryMaxLength))
            errors.Add(AutomationErrors.Invalid(path, $"Use no máximo {Defaults.MaxListEntries} itens, cada um com até {Defaults.ListEntryMaxLength} caracteres."));

        return clean;
    }
}
