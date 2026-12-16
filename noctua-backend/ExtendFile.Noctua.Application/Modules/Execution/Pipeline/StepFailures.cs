using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

public static class StepFailures
{
    /// <summary>Quando o Claude Code não diz a hora da liberação do limite, tenta de novo depois deste intervalo.</summary>
    public static readonly TimeSpan DefaultUsageLimitWait = TimeSpan.FromMinutes(30);

    public static StepOutcome Configuration(StepExecutionContext context, string message)
        => Failed(context, new StepFailure(FailureKind.Configuration, message));

    public static StepOutcome Failed(StepExecutionContext context, StepFailure failure)
        => StepOutcome.Failed(failure, context.BuildDetails(), context.PartialChanges());

    /// <summary>Falha do Claude Code → falha da etapa: configuração não repete, temporária repete com espera (RN-E06).</summary>
    public static StepOutcome FromClaude(StepExecutionContext context, ClaudeFailure failure, DateTime nowUtc)
    {
        if (failure.Kind == ClaudeFailureKind.Cancelled)
            return StepOutcome.Cancelled(context.PartialChanges(), context.BuildDetails());

        return Failed(context, Translate(failure, nowUtc, context.Request.Step.MaxDurationMinutes));
    }

    public static StepFailure Translate(ClaudeFailure failure, DateTime nowUtc, int? maxMinutes = null) => failure.Kind switch
    {
        ClaudeFailureKind.Timeout => new StepFailure(FailureKind.Timeout, failure.Message.Length > 0
            ? failure.Message
            : $"Tempo esgotado{(maxMinutes is null ? "" : $": a etapa passou de {maxMinutes} minutos")}."),
        ClaudeFailureKind.UsageLimit => new StepFailure(
            FailureKind.UsageLimit, failure.Message, failure.ReleaseAtUtc ?? nowUtc + DefaultUsageLimitWait),
        _ when failure.IsConfiguration => new StepFailure(FailureKind.Configuration, failure.Message),
        ClaudeFailureKind.Unknown => new StepFailure(FailureKind.Temporary, failure.Message, RetryLimit: failure.MaxRetries ?? 1),
        _ => new StepFailure(FailureKind.Temporary, failure.Message)
    };
}
