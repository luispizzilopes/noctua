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
