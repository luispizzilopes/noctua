using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Responses;

public record StepRunResponse(
    Guid Id, Guid StepId, string StepKey, int? ItemIndex, int Attempt, StepRunState State,
    DateTime StartedAtUtc, DateTime? FinishedAtUtc, StepOutput? Output, StepFailure? Failure, StepRunDetails? Details)
{
    public static StepRunResponse From(StepRun stepRun) => new(
        stepRun.Id, stepRun.StepId, stepRun.StepKey, stepRun.ItemIndex, stepRun.Attempt, stepRun.State,
        stepRun.StartedAtUtc, stepRun.FinishedAtUtc, stepRun.Output, stepRun.Failure, stepRun.Details);
}

/// <summary>Linha do histórico de execuções (sem o retorno de cada etapa).</summary>
public record RunSummaryResponse(
    Guid Id, Guid AutomationId, string AutomationName, int AutomationVersion, RunState State, TriggerKind Trigger, bool IsTest,
    DateTime ScheduledAtUtc, DateTime? StartedAtUtc, DateTime? FinishedAtUtc, bool WasDelayed, string? Reason)
{
    public static RunSummaryResponse From(Run run) => new(
        run.Id, run.AutomationId, run.AutomationName, run.AutomationVersion, run.State, run.Trigger, run.IsTest,
        run.ScheduledAtUtc, run.StartedAtUtc, run.FinishedAtUtc, run.WasDelayed, run.Reason);
}

public record RunResponse(
    Guid Id, Guid AutomationId, string AutomationName, int AutomationVersion, RunState State, TriggerKind Trigger, bool IsTest,
    AutomationPriority Priority, IReadOnlyDictionary<string, string> Variables,
    DateTime CreatedAtUtc, DateTime ScheduledAtUtc, DateTime? StartedAtUtc, DateTime? FinishedAtUtc, bool WasDelayed,
    string? Reason, Guid? RerunOfId, string? StartFromStepKey, string? NextStepKey, DateTime? ResumeAtUtc,
    bool CancellationRequested, IReadOnlyList<string> PartialChanges, bool Unrestricted, IReadOnlyList<StepRunResponse> Steps)
{
    public static RunResponse From(Run run) => new(
        run.Id, run.AutomationId, run.AutomationName, run.AutomationVersion, run.State, run.Trigger, run.IsTest,
        run.Priority, run.Variables, run.CreatedAtUtc, run.ScheduledAtUtc, run.StartedAtUtc, run.FinishedAtUtc, run.WasDelayed,
        run.Reason, run.RerunOfId, run.StartFromStepKey, run.NextStepKey, run.ResumeAtUtc,
        run.CancellationRequested, run.PartialChanges, run.WasUnrestricted,
        run.StepRuns.OrderBy(s => s.StartedAtUtc).Select(StepRunResponse.From).ToList());
}

/// <summary>Estado da fila e das execuções, também enviado ao vivo e no status da instância.</summary>
public record QueueStatusResponse(int Running, int Queued, int Waiting, int MaxConcurrentRuns, DateTime? PausedUntilUtc);

/// <summary>Uma linha do log da execução (ferramenta usada, texto, bloqueio, consumo...). O payload já vem sem segredos.</summary>
public record RunLogEntryResponse(DateTime TimestampUtc, Guid StepRunId, int Attempt, string Type, System.Text.Json.JsonElement Payload);
