using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.Portability.Format;

/// <summary>Formato de arquivo de exportação e importação (<c>*.noctua.json</c>, JSON UTF-8); ver ADR-09.</summary>
public static class PortabilityFormat
{
    /// <summary>Versão do formato que esta instância grava e a mais nova que sabe ler (RN-A16).</summary>
    public const int CurrentVersion = 5;

    /// <summary>Versão mais antiga que ainda é lida (migrada antes da leitura).</summary>
    public const int MinimumVersion = 1;

    public const string FileExtension = ".noctua.json";

    public const int MaxFileBytes = 5 * 1024 * 1024;
}

/// <summary>
/// O arquivo inteiro. Nunca leva segredos, token local, histórico, tarefas, caminhos absolutos da máquina nem
/// identificadores internos: perfis, quadros e destinos viram nomes; espaços de trabalho e segredos viram pendências.
/// </summary>
public sealed record PortabilityFile(
    int FormatVersion,
    string? NoctuaVersion,
    string? Author,
    DateTime? ExportedAt,
    IReadOnlyList<PortableAutomation>? Automations = null,
    IReadOnlyList<PortableModelProfile>? ModelProfiles = null,
    IReadOnlyList<PortableBoard>? Boards = null);

/// <param name="Pendencies">O que quem importar precisa resolver: espaços de trabalho e segredos citados (RN-A13).</param>
public sealed record PortableAutomation(
    string Name,
    PortableDefinition? Definition = null,
    IReadOnlyList<PortablePendency>? Pendencies = null);

/// <summary>A definição da automação sem identificadores locais: tudo o que era id é nome.</summary>
/// <param name="ModelProfile">Nome do perfil de modelo.</param>
/// <param name="Folder">Pasta como caminho relativo, "Projetos/Kerdos" (até 3 níveis); vazio = raiz (RN-A17). Desde a versão 2 do formato.</param>
public sealed record PortableDefinition(
    string? Description = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<VariableDocument>? Variables = null,
    string? ModelProfile = null,
    PortableDestination? Destination = null,
    PortableSettings? Settings = null,
    IReadOnlyList<PortableStep>? Steps = null,
    IReadOnlyList<PortableTrigger>? Triggers = null,
    PortableAutomationEmail? Email = null,
    string? Folder = null);

/// <summary>
/// O e-mail que a automação envia quando uma execução termina, por nome de conta e de modelo (ids e senha nunca viajam).
/// Usa um modelo <b>ou</b> a mensagem simples.
/// </summary>
public sealed record PortableAutomationEmail(
    string? Account,
    IReadOnlyList<string>? Recipients = null,
    bool Enabled = true,
    EmailSendOn SendOn = EmailSendOn.Always,
    string? Subject = null,
    string? Template = null,
    string? Message = null);

/// <summary>Quadro ou TODO list pelo nome.</summary>
public sealed record PortableDestination(DestinationKind Kind, string Name);

/// <param name="Column">Nome da coluna do quadro de destino.</param>
public sealed record PortableEntryColumn(TaskRunState State, string Column);

public sealed record PortableSettings(
    TaskCreationMode? TaskCreationMode = null,
    IReadOnlyList<PortableEntryColumn>? EntryColumns = null,
    MissedRunPolicy? MissedRunPolicy = null,
    OverlapPolicy? OverlapPolicy = null,
    AutomationPriority? Priority = null,
    int? ApprovalDeadlineHours = null,
    int? MaxRunsPerDay = null,
    decimal? MaxCostPerMonth = null,
    bool? CreateTaskWhenNoAction = null);

/// <param name="ModelProfile">Nome do perfil de modelo da etapa.</param>
/// <param name="Workspace">Chave da pendência de espaço de trabalho (o nome do espaço), nunca o caminho.</param>
/// <param name="ContextFiles">Sempre relativos ao espaço de trabalho.</param>
/// <param name="Unrestricted">Informativo: o modo "sem restrições" não é importado, precisa ser confirmado de novo (RN-P04).</param>
/// <param name="Http">A requisição de uma etapa HTTP: URL, headers, query e body com as referências <c>{segredos.NOME}</c> por nome, nunca valores (RN-H15).</param>
/// <param name="Polling">A definição de uma etapa de polling (requisição inicial, consulta, condições, intervalo, prazo e limites), sem o histórico das consultas (RN-H28).</param>
/// <param name="Callback">A definição de uma etapa de callback (requisição, prazo, ação ao vencer, remetente por nome de segredo e condição de falha); nunca leva token, hash nem a URL pública (RN-H29, RN-H37).</param>
/// <param name="Links">As saídas da etapa; já usam a chave da etapa de destino, não identificadores.</param>
public sealed record PortableStep(
    string Key,
    string Name,
    string Instruction,
    ActionType ActionType,
    string? ModelProfile = null,
    string? Workspace = null,
    PermissionSet? Permissions = null,
    int? MaxDurationMinutes = null,
    int? MaxRetries = null,
    IReadOnlyList<ReturnField>? ReturnFields = null,
    IReadOnlyList<string>? ContextFiles = null,
    PortableDestination? DestinationOverride = null,
    bool Optional = false,
    RepeatSettings? Repeat = null,
    bool Unrestricted = false,
    IReadOnlyList<LinkDocument>? Links = null,
    PortableStepEmail? Email = null,
    StepHttp? Http = null,
    StepPolling? Polling = null,
    StepCallback? Callback = null);

/// <summary>O envio de uma etapa de e-mail, por nome: ids de conta e de modelo não viajam (a conta tem senha e é de quem a cadastrou).</summary>
public sealed record PortableStepEmail(
    string? Account,
    IReadOnlyList<string>? Recipients = null,
    string? Template = null,
    string? Subject = null,
    ExtendFile.Noctua.Domain.Modules.Email.Enums.EmailFormat? Format = null);

/// <param name="Schedule">A agenda; num gatilho encadeado o <c>sourceAutomationId</c> vai vazio.</param>
/// <param name="SourceAutomation">Gatilho encadeado: nome da automação de origem.</param>
public sealed record PortableTrigger(
    Schedule Schedule,
    string? SourceAutomation = null,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null,
    int? MaxRuns = null,
    string? TimeZoneId = null);

/// <param name="Key">Espaço de trabalho: o nome dele. Segredo: o nome do segredo.</param>
/// <param name="Expects">Espaço de trabalho: repositório ou pasta.</param>
/// <param name="Steps">Chaves das etapas afetadas.</param>
public sealed record PortablePendency(
    PendencyKind Kind,
    string Key,
    WorkspaceKind? Expects = null,
    IReadOnlyList<string>? Steps = null);

public sealed record PortableModelProfile(
    string Name,
    string Model,
    string? Provider = null,
    ClaudeEffort? Effort = null,
    int? MaxTurns = null,
    string? FallbackModel = null);

/// <summary>Só a estrutura: nome e colunas, nunca cartões.</summary>
public sealed record PortableBoard(string Name, IReadOnlyList<string>? Columns = null);
