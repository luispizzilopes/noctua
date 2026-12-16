using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

/// <summary>
/// Item da fila em memória: o necessário para ordenar (prioridade, horário previsto, criação — RN-L03) e para saber se o
/// espaço de trabalho da próxima etapa está livre (RN-L02).
/// </summary>
public sealed record QueuedRun(
    Guid RunId, Guid AutomationId, AutomationPriority Priority, DateTime ScheduledAtUtc, DateTime CreatedAtUtc, Guid? WorkspaceId);
