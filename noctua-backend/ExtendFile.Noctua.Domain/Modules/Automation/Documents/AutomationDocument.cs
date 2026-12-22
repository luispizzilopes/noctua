using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Documents;

/// <summary>
/// A definição completa de uma automação, no formato único usado pela API (documento inteiro), pelas versões
/// (snapshot) e pelos modelos prontos. Campos ausentes recebem os padrões; os identificadores das etapas e dos
/// gatilhos (opcionais na entrada) dão a identidade estável usada nas diferenças entre versões.
/// </summary>
public sealed record AutomationDocument(
    string Name,
    string? Description = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<VariableDocument>? Variables = null,
    Guid? ModelProfileId = null,
    DestinationRef? Destination = null,
    SettingsDocument? Settings = null,
    IReadOnlyList<StepDocument>? Steps = null,
    IReadOnlyList<TriggerDocument>? Triggers = null);

public sealed record VariableDocument(string Name, string? DefaultValue = null, string? Description = null);

/// <param name="TaskCreationMode">Padrão: uma tarefa por execução (RN-K03).</param>
/// <param name="EntryColumns">Coluna de entrada por estado da execução, quando o destino é um quadro (RN-K08).</param>
/// <param name="MissedRunPolicy">Padrão: executar uma vez ao voltar (RN-G05).</param>
/// <param name="OverlapPolicy">Padrão: pular (RN-G08).</param>
/// <param name="Priority">Padrão: normal (RN-L03).</param>
/// <param name="ApprovalDeadlineHours">Nulo: o padrão da instância (RN-S09).</param>
/// <param name="MaxRunsPerDay">Orçamento (RN-L05); nulo = sem limite. Só configuração aqui.</param>
/// <param name="MaxCostPerMonth">Orçamento (RN-L05); nulo = sem limite. Só configuração aqui.</param>
/// <param name="CreateTaskWhenNoAction">"Concluída sem ação" gera tarefa (RN-K05); desligado por padrão.</param>
/// <param name="ItemSource">Modo "uma por item encontrado" sem repetição: de qual etapa e campo de lista saem os itens (RN-K03).</param>
public sealed record SettingsDocument(
    TaskCreationMode? TaskCreationMode = null,
    IReadOnlyList<EntryColumnDocument>? EntryColumns = null,
    MissedRunPolicy? MissedRunPolicy = null,
    OverlapPolicy? OverlapPolicy = null,
    AutomationPriority? Priority = null,
    int? ApprovalDeadlineHours = null,
    int? MaxRunsPerDay = null,
    decimal? MaxCostPerMonth = null,
    bool? CreateTaskWhenNoAction = null,
    ItemSourceDocument? ItemSource = null);

/// <summary>A etapa e o campo de lista que alimentam as tarefas do modo "uma por item encontrado".</summary>
public sealed record ItemSourceDocument(string StepKey, string Field);

public sealed record EntryColumnDocument(TaskRunState State, Guid ColumnId);

/// <param name="Id">Ausente: etapa nova. Presente: a etapa existente com essa identidade (renomear a chave preserva a identidade).</param>
/// <param name="Key">Chave técnica usada em <c>{etapas.&lt;chave&gt;...}</c>.</param>
/// <param name="Permissions">Ausente: os padrões do tipo de ação.</param>
/// <param name="MaxDurationMinutes">Ausente: o padrão do tipo de ação (30 min; 90 min para Código).</param>
/// <param name="MaxRetries">Ausente: o padrão da instância (RN-E06).</param>
/// <param name="ReturnFields">Ausente: o retorno esperado do tipo de ação.</param>
/// <param name="Unrestricted">Modo "sem restrições" (RN-P04): exige <paramref name="UnrestrictedConfirmation"/>.</param>
/// <param name="Email">Só nas etapas do tipo E-mail: conta, destinatários e modelo; a mensagem simples é a <paramref name="Instruction"/>.</param>
/// <param name="Http">Só nas etapas do tipo HTTP: a requisição (RN-H02).</param>
/// <param name="Polling">Só nas etapas do tipo HTTP com polling: requisições, condições e limites (RN-H16).</param>
/// <param name="Callback">Só nas etapas do tipo HTTP com callback: requisição, prazo, remetente e condição de falha (RN-H29).</param>
/// <param name="Links">Saídas da etapa, na ordem em que as condições são avaliadas (RN-S15).</param>
public sealed record StepDocument(
    string Key,
    string Name,
    string Instruction,
    ActionType ActionType,
    Guid? Id = null,
    Guid? ModelProfileId = null,
    Guid? WorkspaceId = null,
    PermissionSet? Permissions = null,
    int? MaxDurationMinutes = null,
    int? MaxRetries = null,
    IReadOnlyList<ReturnField>? ReturnFields = null,
    IReadOnlyList<string>? ContextFiles = null,
    DestinationRef? DestinationOverride = null,
    bool Optional = false,
    RepeatSettings? Repeat = null,
    bool Unrestricted = false,
    UnrestrictedConfirmation? UnrestrictedConfirmation = null,
    IReadOnlyList<LinkDocument>? Links = null,
    StepEmail? Email = null,
    StepHttp? Http = null,
    StepPolling? Polling = null,
    StepCallback? Callback = null);

/// <summary>Confirmação dupla do modo "sem restrições": o aceite e o nome da etapa digitado pelo usuário (RN-P04).</summary>
public sealed record UnrestrictedConfirmation(bool Confirmed, string StepName);

/// <param name="To">Chave da etapa seguinte.</param>
public sealed record LinkDocument(
    string To,
    Condition? Condition = null,
    LinkTiming? Timing = null,
    bool RequiresApproval = false,
    ApprovalPolicy? ApprovalPolicy = null);

public sealed record TriggerDocument(
    Schedule Schedule,
    Guid? Id = null,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null,
    int? MaxRuns = null,
    string? TimeZoneId = null);
