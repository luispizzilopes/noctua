using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

public enum NextActionKind
{
    RunStep = 1,
    Wait = 2,
    RequestApproval = 3,
    Finish = 4
}

/// <summary>O que fazer com a execução depois de uma etapa (decidido por <see cref="INextStepResolver"/>).</summary>
public sealed record NextAction(
    NextActionKind Kind, string? StepKey = null, DateTime? ResumeAtUtc = null, RunState? FinalState = null, string? Reason = null,
    ApprovalPolicy? ApprovalPolicy = null)
{
    public static NextAction RunStep(string stepKey) => new(NextActionKind.RunStep, StepKey: stepKey);

    /// <summary>Espera até <paramref name="resumeAtUtc"/> e então roda a etapa <paramref name="stepKey"/>.</summary>
    public static NextAction Wait(string stepKey, DateTime resumeAtUtc) => new(NextActionKind.Wait, stepKey, resumeAtUtc);

    public static NextAction RequestApproval(string stepKey, ApprovalPolicy? policy = null)
        => new(NextActionKind.RequestApproval, stepKey, ApprovalPolicy: policy);

    public static NextAction Finish(RunState state, string? reason = null) => new(NextActionKind.Finish, FinalState: state, Reason: reason);
}
