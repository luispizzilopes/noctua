using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Responses;

public record StepRunResponse(
    Guid Id, Guid StepId, string StepKey, int? ItemIndex, int Attempt, StepRunState State,
    DateTime StartedAtUtc, DateTime? FinishedAtUtc, StepOutput? Output, StepFailure? Failure, StepRunDetails? Details,
    Guid? ReusedFromRunId = null, PollStateResponse? Poll = null)
{
    public static StepRunResponse From(StepRun stepRun) => new(
        stepRun.Id, stepRun.StepId, stepRun.StepKey, stepRun.ItemIndex, stepRun.Attempt, stepRun.State,
        stepRun.StartedAtUtc, stepRun.FinishedAtUtc, stepRun.Output, stepRun.Failure, stepRun.Details, stepRun.ReusedFromRunId,
        stepRun.Poll is { } poll ? PollStateResponse.From(poll) : null);
}

/// <summary>A espera de consulta de uma etapa de polling (RN-H23 a RN-H25); a resposta inicial fica fora, só o histórico mascarado a mostra.</summary>
public record PollStateResponse(
    PollPhase Phase, int Attempts, int ConsecutiveFailures, DateTime? DeadlineAtUtc, DateTime? NextPollAtUtc, DateTime? LastPollEndedAtUtc,
    bool InFlight, int AttemptsPruned)
{
    public static PollStateResponse From(PollState poll) => new(
        poll.Phase, poll.Attempts, poll.ConsecutiveFailures, poll.DeadlineAtUtc, poll.NextPollAtUtc, poll.LastPollEndedAtUtc,
        poll.InFlight, poll.AttemptsPruned);
}

public record PollAttemptResponse(
    Guid Id, Guid StepRunId, int Number, DateTime StartedAtUtc, long DurationMs, int? HttpStatus, PollAttemptResult Result,
    bool Manual, string? ManualBy, string? Summary)
{
    public static PollAttemptResponse From(StepPollAttempt a) => new(
        a.Id, a.StepRunId, a.Number, a.StartedAtUtc, a.DurationMs, a.HttpStatus, a.Result, a.Manual, a.ManualBy, a.Summary);
}

/// <summary>
/// A espera de um callback (RN-H32). O token nunca vai na resposta: só o caminho mascarado (RN-H44). O corpo recebido também fica de
/// fora; quem quiser vê o resumo mascarado no log e o retorno da etapa.
/// </summary>
public record CallbackWaitResponse(
    Guid Id, Guid StepRunId, string StepKey, int? ItemIndex, CallbackStatus Status, bool Accepted, DateTime ExpiresAtUtc, int Extensions,
    int MaxExtensions, DateTime? WarnedAtUtc, DateTime? ConsumedAtUtc, bool ReceivedManually, string? ReceivedBy, string MaskedPath)
{
    public const string MaskedCallbackPath = "/api/v1/callbacks/••••";

    public static CallbackWaitResponse From(CallbackWait w) => new(
        w.Id, w.StepRunId, w.StepKey, w.ItemIndex, w.Status, w.Accepted, w.ExpiresAtUtc, w.Extensions, w.MaxExtensions, w.WarnedAtUtc,
        w.ConsumedAtUtc, w.ReceivedManually, w.ReceivedBy, MaskedCallbackPath);
}

/// <summary>De onde a execução retomada veio e os ajustes que valeram só para ela (RN-E13, RN-E14).</summary>
public record ResumeOriginResponse(
    Guid RunId, string FromStepKey, string? InstructionOverride, IReadOnlyDictionary<string, string> VariableOverrides);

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
    bool CancellationRequested, IReadOnlyList<string> PartialChanges, bool Unrestricted, IReadOnlyList<StepRunResponse> Steps,
    IReadOnlyList<ApprovalResponse> Approvals, IReadOnlyList<ItemRunResponse> Items, IReadOnlyList<OutputVersionResponse> OutputVersions,
    IReadOnlyList<ConditionEvaluationResponse> Evaluations, Guid? OriginRunId = null, Guid? TriggerId = null,
    ResumeOriginResponse? ResumeOrigin = null, WaitReason? WaitReason = null, IReadOnlyList<PollAttemptResponse>? PollAttempts = null,
    IReadOnlyList<CallbackWaitResponse>? CallbackWaits = null)
{
    public static RunResponse From(Run run) => new(
        run.Id, run.AutomationId, run.AutomationName, run.AutomationVersion, run.State, run.Trigger, run.IsTest,
        run.Priority, run.Variables, run.CreatedAtUtc, run.ScheduledAtUtc, run.StartedAtUtc, run.FinishedAtUtc, run.WasDelayed,
        run.Reason, run.RerunOfId, run.StartFromStepKey, run.NextStepKey, run.ResumeAtUtc,
        run.CancellationRequested, run.PartialChanges, run.WasUnrestricted,
        run.StepRuns.OrderBy(s => s.StartedAtUtc).Select(StepRunResponse.From).ToList(),
        run.Approvals.OrderBy(a => a.RequestedAtUtc).Select(a => new ApprovalResponse(
            a.Id, a.StepRunId, a.SourceStepKey, a.ItemIndex, a.NextStepKey, a.RequestedAtUtc, a.ExpiresAtUtc, a.WarnedAtUtc,
            a.DecidedAtUtc, a.Decision, a.Comment, a.OnExpire, a.ExtensionCount, a.MaxExtensions)).ToList(),
        run.ItemRuns.OrderBy(i => i.RepeatStepKey).ThenBy(i => i.Index).Select(i => new ItemRunResponse(
            i.RepeatStepKey, i.Index, i.Value, i.State, i.Summary, i.FailureMessage)).ToList(),
        run.OutputVersions.OrderBy(v => v.StepRunId).ThenBy(v => v.Version).Select(v => new OutputVersionResponse(
            v.StepRunId, v.Version, v.Output, v.Edited, v.CreatedAtUtc)).ToList(),
        run.ConditionEvaluations.OrderBy(e => e.EvaluatedAtUtc).ThenBy(e => e.LinkIndex).Select(e => new ConditionEvaluationResponse(
            e.StepRunId, e.LinkIndex, e.Kind, e.Result, e.Reason)).ToList(),
        run.OriginRunId, run.TriggerId,
        run.ResumeOrigin is { } origin ? new ResumeOriginResponse(origin.RunId, origin.FromStepKey, origin.InstructionOverride, origin.VariableOverrides) : null,
        run.WaitReason,
        run.PollAttempts.OrderBy(a => a.StepRunId).ThenBy(a => a.Number).Select(PollAttemptResponse.From).ToList(),
        run.CallbackWaits.OrderBy(w => w.CreatedAtUtc).Select(CallbackWaitResponse.From).ToList());
}

/// <summary>Estado da fila e das execuções, também enviado ao vivo e no status da instância.</summary>
public record QueueStatusResponse(int Running, int Queued, int Waiting, int MaxConcurrentRuns, DateTime? PausedUntilUtc);

/// <summary>Uma linha do log da execução (ferramenta usada, texto, bloqueio, consumo...). O payload já vem sem segredos.</summary>
public record RunLogEntryResponse(DateTime TimestampUtc, Guid StepRunId, int Attempt, string Type, System.Text.Json.JsonElement Payload);

public record ApprovalResponse(
    Guid Id, Guid StepRunId, string SourceStepKey, int? ItemIndex, string NextStepKey, DateTime RequestedAtUtc, DateTime ExpiresAtUtc,
    DateTime? WarnedAtUtc, DateTime? DecidedAtUtc, ApprovalDecision Decision, string? Comment,
    ExtendFile.Noctua.Domain.Modules.Automation.Enums.ExpiryAction OnExpire, int ExtensionCount, int MaxExtensions);

public record ItemRunResponse(string RepeatStepKey, int Index, string Value, ItemRunState State, string? Summary, string? FailureMessage);

public record OutputVersionResponse(Guid StepRunId, int Version, StepOutput Output, bool Edited, DateTime CreatedAtUtc);

public record ConditionEvaluationResponse(
    Guid StepRunId, int LinkIndex, ExtendFile.Noctua.Domain.Modules.Automation.Enums.ConditionKind Kind, bool Result, string? Reason);
