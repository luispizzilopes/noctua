using ExtendFile.Noctua.BuildingBlocks.Common.Interfaces.Events;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Events;

/// <summary>A execução entrou (ou voltou) na fila. Leva o que a fila em memória precisa para ordenar e travar o espaço.</summary>
public record RunQueued(
    Guid RunId, Guid AutomationId, AutomationPriority Priority, DateTime ScheduledAtUtc, DateTime CreatedAtUtc, Guid? WorkspaceId) : IDomainEvent;

public record RunStarted(Guid RunId, Guid AutomationId) : IDomainEvent;

public record StepCompleted(Guid RunId, Guid AutomationId, string StepKey, StepRunState State) : IDomainEvent;

/// <summary>Toda mudança de estado da execução (alimenta o tempo real).</summary>
public record RunStateChanged(Guid RunId, Guid AutomationId, RunState? From, RunState To) : IDomainEvent;

public record RunFinished(Guid RunId, Guid AutomationId, RunState State, bool IsTest) : IDomainEvent;

/// <summary>As falhas seguidas chegaram ao limite e a automação foi suspensa (RN-E07); a notificação nasce daqui.</summary>
public record AutomationFailureThresholdReached(Guid AutomationId, int Failures) : IDomainEvent;

/// <summary>Uma ação foi negada por falta de permissão (RN-P05); alimenta a notificação.</summary>
public record ActionBlocked(Guid RunId, Guid AutomationId, string StepKey, string Tool, string? Target) : IDomainEvent;

/// <summary>O modelo principal estava indisponível ou limitado e a etapa rodou com o reserva (RN-M04).</summary>
public record ModelSwitched(Guid RunId, Guid AutomationId, string StepKey, string FromModel, string ToModel) : IDomainEvent;

/// <summary>O Claude Code informou limite de uso; a fila toda pausa até <paramref name="ReleaseAtUtc"/> (RN-L04).</summary>
public record UsageLimitReached(Guid RunId, Guid AutomationId, DateTime? ReleaseAtUtc) : IDomainEvent;

/// <summary>A execução parou esperando aprovação (RN-S08); gera a tarefa e a notificação de aprovação pendente.</summary>
public record ApprovalRequested(Guid RunId, Guid AutomationId, string StepKey, string NextStepKey, DateTime ExpiresAtUtc) : IDomainEvent;

/// <summary>Falta até 1 h para a aprovação expirar (RN-S09); emitido uma única vez por aprovação.</summary>
public record ApprovalExpiringSoon(Guid RunId, Guid AutomationId, DateTime ExpiresAtUtc) : IDomainEvent;

public record ApprovalExtended(Guid RunId, Guid AutomationId, DateTime ExpiresAtUtc) : IDomainEvent;

public record ApprovalResolved(Guid RunId, Guid AutomationId, ApprovalDecision Decision) : IDomainEvent;

/// <summary>
/// Um gatilho teve ocorrências perdidas seguidas porque a máquina estava desligada (RN-G07): o horário costuma cair com ela
/// parada. Emitido quando o contador chega a 3.
/// </summary>
public record MissedRunsDetected(Guid AutomationId, Guid TriggerId, int ConsecutiveMisses) : IDomainEvent;

/// <summary>A tarefa do resultado não pôde ser entregue (destino excluído, por exemplo); gera notificação (RN-E03).</summary>
public record TaskDeliveryFailed(Guid RunId, Guid AutomationId, string Reason) : IDomainEvent;

/// <summary>Um PR foi aberto por uma etapa (RN-P08); alimenta a notificação.</summary>
public record PullRequestOpened(Guid RunId, Guid AutomationId, string StepKey, string Url) : IDomainEvent;

/// <summary>A automação foi ativada ou retomada; resolve a notificação de suspensão (RN-N04).</summary>
public record AutomationActivated(Guid AutomationId) : IDomainEvent;

/// <summary>
/// O orçamento da automação foi atingido e novas execuções passam a ser puladas até o próximo período (RN-L05). Emitido uma
/// única vez por automação e período: <paramref name="PeriodKey"/> é o dia (<c>yyyyMMdd</c>) ou o mês (<c>yyyyMM</c>).
/// </summary>
public record BudgetReached(Guid AutomationId, ExtendFile.Noctua.Domain.Modules.Automation.Enums.BudgetPeriod Period, string PeriodKey) : IDomainEvent;

/// <summary>Uma consulta de uma etapa de polling terminou (RN-H24); alimenta o tempo real, depois do commit.</summary>
public record PollAttemptRecorded(
    Guid RunId, Guid AutomationId, string StepKey, Guid StepRunId, int Number, int? HttpStatus, PollAttemptResult Result, DateTime? NextPollAtUtc) : IDomainEvent;

/// <summary>A execução parou esperando o callback de uma etapa (RN-H32); alimenta o tempo real.</summary>
public record CallbackWaiting(Guid RunId, Guid AutomationId, string StepKey, Guid StepRunId, DateTime ExpiresAtUtc) : IDomainEvent;

/// <summary>O callback chegou e consumiu o token (RN-H38); alimenta o tempo real, nunca leva o token.</summary>
public record CallbackReceived(Guid RunId, Guid AutomationId, string StepKey, Guid StepRunId, bool Manual) : IDomainEvent;

/// <summary>Falta até 1 h para o prazo da espera de callback vencer (RN-H43); emitido uma vez por prazo.</summary>
public record CallbackExpiringSoon(Guid RunId, Guid AutomationId, string StepKey, DateTime ExpiresAtUtc) : IDomainEvent;

/// <summary>O prazo da espera de callback venceu sem chamada (RN-H32); <paramref name="Followed"/> diz se a execução segue com <c>sem_resposta</c>.</summary>
public record CallbackExpired(Guid RunId, Guid AutomationId, string StepKey, bool Followed) : IDomainEvent;

public record CallbackExtended(Guid RunId, Guid AutomationId, string StepKey, DateTime ExpiresAtUtc) : IDomainEvent;
