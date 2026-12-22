using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Dashboard;

public record StateCountResponse(RunState State, int Count);

/// <param name="SourceStepName">Nome da etapa que terminou; a chave quando a versão da automação não pôde ser lida.</param>
/// <param name="NextStepName">Nome da etapa que a aprovação libera; a chave quando a versão da automação não pôde ser lida.</param>
/// <param name="ExternalEffect">A etapa liberada tem efeito externo (RN-S27); nulo quando a versão da automação não pôde ser lida.</param>
public record PendingApprovalResponse(
    Guid RunId, Guid AutomationId, string AutomationName, string SourceStepKey, string SourceStepName, string NextStepKey,
    string NextStepName, DateTime RequestedAtUtc, DateTime ExpiresAtUtc, ExpiryAction OnExpire, int ExtensionCount, int MaxExtensions,
    bool? ExternalEffect);

public record RecentFailureResponse(Guid RunId, Guid AutomationId, string AutomationName, RunState State, string? Reason, DateTime FinishedAtUtc);

public record UpcomingRunResponse(Guid AutomationId, string AutomationName, DateTime AtUtc, DateTimeOffset LocalAt, string TimeZoneId);

/// <summary>O que o usuário precisa ver ao abrir o Noctua (tela inicial).</summary>
/// <param name="Last24h">Execuções que terminaram nas últimas 24 h, por estado.</param>
/// <param name="Queue">Rodando, na fila, em espera e a pausa global por limite de uso, com o horário de liberação.</param>
public record DashboardResponse(
    DateTime GeneratedAtUtc,
    IReadOnlyList<StateCountResponse> Last24h,
    IReadOnlyList<PendingApprovalResponse> PendingApprovals,
    IReadOnlyList<RecentFailureResponse> RecentFailures,
    IReadOnlyList<UpcomingRunResponse> NextRuns,
    QueueStatusResponse Queue,
    ClaudeCodeStatusResponse ClaudeCode,
    AvailabilityResponse Availability);

public record UsageTotalsResponse(int Runs, long DurationMs, long InputTokens, long OutputTokens, decimal? CostUsd);

/// <param name="CostBudgetIgnored">A automação tem custo máximo mensal, mas a conta do Claude Code não informa custo: o máximo é ignorado (RN-L05).</param>
public record AutomationUsageResponse(
    Guid AutomationId, string AutomationName, int Runs, IReadOnlyList<StateCountResponse> ByState, long DurationMs,
    long InputTokens, long OutputTokens, decimal? CostUsd, bool CostBudgetIgnored);

/// <param name="SwitchedInSteps">Etapas que rodaram com este modelo por causa da troca para o reserva (RN-M04).</param>
public record ModelUsageResponse(
    string Model, int Steps, long DurationMs, long InputTokens, long OutputTokens, decimal? CostUsd, int SwitchedInSteps);

/// <summary>Consumo dos últimos 7 ou 30 dias, por automação e por modelo (RN-L06).</summary>
public record UsageResponse(
    int Days, DateTime FromUtc, DateTime ToUtc, UsageTotalsResponse Total,
    IReadOnlyList<AutomationUsageResponse> ByAutomation, IReadOnlyList<ModelUsageResponse> ByModel);
