namespace ExtendFile.Noctua.Application.Modules.Instance.Responses;

/// <param name="Utilization">De 0 a 1: o quanto da janela do plano já foi usado.</param>
/// <param name="ResetsAtUtc">Quando a janela reinicia.</param>
/// <param name="Expired">A janela já reiniciou desde a leitura: o uso volta a zero e o valor real só aparece na próxima chamada ao Claude.</param>
public record UsageWindowResponse(double Utilization, DateTime ResetsAtUtc, bool Expired);

/// <summary>
/// O uso do plano do Claude (sessão de 5 horas e semana), como o próprio Claude Code informou na última chamada. Sem chamada
/// recente o valor fica velho: <paramref name="CapturedAtUtc"/> diz de quando é. Vazio se nunca houve leitura.
/// </summary>
public record ClaudeUsageResponse(UsageWindowResponse? FiveHour, UsageWindowResponse? SevenDay, DateTime? CapturedAtUtc);

/// <summary>O nome e o e-mail que o git da máquina usa nos commits (<c>user.name</c> e <c>user.email</c>).</summary>
public record GitProfileResponse(string? Name, string? Email);

/// <param name="Id">Identificador estável (ex.: <c>python</c>).</param>
/// <param name="Category">Linguagem, gerenciador de pacotes ou ferramenta.</param>
/// <param name="Required">O Noctua precisa dela para rodar.</param>
/// <param name="SuggestedCommands">O que colocar em "Comandos liberados" de uma etapa para usar a ferramenta (já com o nome do programa que existe nesta máquina).</param>
public record InstalledToolResponse(
    string Id,
    string Name,
    string Category,
    string Description,
    bool Required,
    bool Installed,
    string? Version,
    IReadOnlyList<string> SuggestedCommands);

public record InstalledToolsResponse(IReadOnlyList<InstalledToolResponse> Tools, DateTime CheckedAtUtc);

/// <param name="PermissionName">O nome para colocar em "Integrações (MCP) liberadas" de uma etapa (o do Claude Code, sem espaços e símbolos).</param>
/// <param name="Kind"><c>remote</c> (servidor na internet) ou <c>local</c> (programa na máquina).</param>
/// <param name="Origin">O host (remoto) ou o nome do programa (local); nunca argumentos nem cabeçalhos.</param>
/// <param name="Connector">Conector da conta Claude (claude.ai), não configurado nesta máquina.</param>
/// <param name="State"><c>connected</c>, <c>needsAuthentication</c> ou <c>failed</c>.</param>
public record McpServerResponse(string Name, string PermissionName, string Kind, string Origin, bool Connector, string State);

public record McpServersResponse(IReadOnlyList<McpServerResponse> Servers, DateTime CheckedAtUtc);
