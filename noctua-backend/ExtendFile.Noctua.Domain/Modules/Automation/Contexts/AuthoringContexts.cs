using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Contexts;

public sealed record WorkspaceInfo(string Name, string Path, WorkspaceKind Kind, bool Available);

/// <param name="ColumnIds">Colunas do quadro; vazio para TODO lists.</param>
public sealed record DestinationInfo(DestinationKind Kind, string Name, IReadOnlySet<Guid> ColumnIds);

/// <summary>Automação (não arquivada, não excluída) e as automações que a disparam por gatilho encadeado.</summary>
public sealed record ChainNode(string Name, IReadOnlyCollection<Guid> Sources);

/// <summary>
/// O que o agregado precisa saber do resto do sistema para validar ao salvar. O caso de uso monta; o agregado decide.
/// </summary>
/// <param name="MinIntervalMinutes">Intervalo mínimo entre execuções (RN-G03).</param>
/// <param name="Workspaces">Espaços de trabalho conhecidos, por id (só os referenciados).</param>
/// <param name="Destinations">Destinos conhecidos, por id (só os referenciados).</param>
/// <param name="ChainGraph">Demais automações e seus gatilhos encadeados, para barrar ciclos (RN-S11).</param>
/// <param name="Tags">Etiquetas já cadastradas (ou criadas pelo caso de uso) pelo nome normalizado; o nome que faltar vira uma nova etiqueta.</param>
public sealed record AuthoringRules(
    DateTime NowUtc,
    int MinIntervalMinutes,
    IReadOnlyDictionary<Guid, WorkspaceInfo> Workspaces,
    IReadOnlyDictionary<Guid, DestinationInfo> Destinations,
    IReadOnlyDictionary<Guid, ChainNode> ChainGraph,
    IReadOnlyDictionary<string, Tag>? Tags = null)
{
    public static AuthoringRules Minimal(DateTime nowUtc, int minIntervalMinutes = 5) => new(
        nowUtc, minIntervalMinutes,
        new Dictionary<Guid, WorkspaceInfo>(),
        new Dictionary<Guid, DestinationInfo>(),
        new Dictionary<Guid, ChainNode>());
}

public sealed record ModelProfileInfo(string Name, string Model);

/// <summary>Tudo o que a validação de ativação (RN-A05) consulta fora da definição.</summary>
/// <param name="ClaudeReady">O Claude Code está instalado e pronto (RN-M07).</param>
/// <param name="SecretNames">Segredos existentes (RN-P10).</param>
/// <param name="ModelProfiles">Perfis de modelo existentes, por id.</param>
/// <param name="FailedModels">Modelos cujo último teste falhou (RN-M03).</param>
/// <param name="EmailAccountIds">Contas de e-mail existentes entre as usadas pelas etapas de e-mail.</param>
/// <param name="EmailTemplateIds">Modelos de e-mail existentes entre os usados pelas etapas de e-mail.</param>
/// <param name="ShellReady">O sistema tem o que os passos com comandos exigem (no Windows, o Git for Windows).</param>
public sealed record ActivationContext(
    AuthoringRules Rules,
    bool ClaudeReady,
    string? ClaudeMessage,
    IReadOnlySet<string> SecretNames,
    IReadOnlyDictionary<Guid, ModelProfileInfo> ModelProfiles,
    IReadOnlySet<string> FailedModels,
    IReadOnlySet<Guid>? EmailAccountIds = null,
    IReadOnlySet<Guid>? EmailTemplateIds = null,
    bool ShellReady = true,
    string? ShellMessage = null);
