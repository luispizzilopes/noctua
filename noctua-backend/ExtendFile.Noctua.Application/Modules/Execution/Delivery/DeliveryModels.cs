using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Delivery;

public enum DeliveryTriggerKind
{
    /// <summary>A execução entrou na fila (começou ou recomeçou).</summary>
    Queued = 1,
    StepCompleted = 2,
    ApprovalRequested = 3,
    ApprovalResolved = 4,
    ActionBlocked = 5,
    Finished = 6
}

/// <param name="StepKey">A etapa que concluiu, quando o gatilho é <see cref="DeliveryTriggerKind.StepCompleted"/> ou <see cref="DeliveryTriggerKind.ActionBlocked"/>.</param>
public sealed record DeliveryTrigger(DeliveryTriggerKind Kind, string? StepKey = null);

/// <summary>Tudo o que uma estratégia olha para decidir quais tarefas existem agora. Sem I/O: a estratégia só planeja.</summary>
public sealed record DeliveryInput(
    Run Run, AutomationAggregate Automation, AutomationDocument Definition, RunResult Snapshot, DeliveryTrigger Trigger, DateTime NowUtc)
{
    public DestinationRef? DefaultDestination => Automation.Destination;

    public DestinationRef? DestinationOf(string stepKey)
        => Definition.Steps?.FirstOrDefault(s => s.Key == stepKey)?.DestinationOverride ?? DefaultDestination;
}

/// <summary>
/// Uma tarefa que deve existir (ou ser atualizada) neste momento. <see cref="LinkKey"/> a identifica dentro da execução:
/// é o que torna a entrega idempotente (RN-K03).
/// </summary>
public sealed record TaskIntent(
    string LinkKey, string Title, string? Summary, TaskRunState State, IReadOnlyList<TaskArtifact> Artifacts, DestinationRef Destination);

/// <param name="Removals">Chaves de tarefas que a execução criou e que não deveriam existir (ex.: terminou "sem ação" com a opção desligada).</param>
public sealed record DeliveryPlan(IReadOnlyList<TaskIntent> Intents, IReadOnlyList<string> Removals)
{
    public static DeliveryPlan Empty { get; } = new([], []);
}

public static class TaskStates
{
    /// <summary>Estado da execução como a tarefa o mostra. Nulo: execução pulada, que nunca gera tarefa (RN-K05).</summary>
    public static TaskRunState? For(RunState state) => state switch
    {
        RunState.Skipped => null,
        RunState.AwaitingApproval => TaskRunState.AwaitingApproval,
        RunState.Completed => TaskRunState.Succeeded,
        RunState.CompletedWithoutAction => TaskRunState.CompletedWithoutAction,
        RunState.CompletedWithFailures or RunState.Failed => TaskRunState.Failed,
        RunState.Rejected or RunState.Expired or RunState.Cancelled => TaskRunState.Cancelled,
        _ => TaskRunState.Running
    };
}
