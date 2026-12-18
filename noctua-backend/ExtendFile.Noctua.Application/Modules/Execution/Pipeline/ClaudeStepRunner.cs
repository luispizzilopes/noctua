using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

/// <param name="Text">Texto final do Claude; nulo quando a execução falhou.</param>
public sealed record ClaudeRunResult(string? Text, ClaudeFailure? Failure);

/// <summary>
/// Uma chamada ao Claude Code dentro de uma etapa: monta a invocação a partir do contexto, acompanha os eventos
/// (log ao vivo, ações bloqueadas, arquivos tocados, consumo) e, se o modelo principal estiver indisponível ou limitado,
/// repete uma vez com o reserva (RN-M04). Usada pela invocação inicial e pelas correções de formato.
/// </summary>
public sealed class ClaudeStepRunner
{
    private static readonly HashSet<string> EditTools = ["Write", "Edit", "MultiEdit", "NotebookEdit"];

    private static readonly HashSet<ClaudeFailureKind> FallbackFailures =
        [ClaudeFailureKind.UsageLimit, ClaudeFailureKind.ModelUnavailable, ClaudeFailureKind.ModelNotFound];

    private readonly IClaudeCodeRunner _claude;

    public ClaudeStepRunner(IClaudeCodeRunner claude)
    {
        _claude = claude;
    }

    public async Task<ClaudeRunResult> RunAsync(
        StepExecutionContext context, string instruction, string? resumeSessionId, CancellationToken cancellationToken)
    {
        while (true)
        {
            var result = await RunOnceAsync(context, instruction, resumeSessionId, cancellationToken);

            if (result.Failure is { } failure && FallbackFailures.Contains(failure.Kind) && CanSwitchModel(context))
            {
                var from = context.CurrentModel!;
                context.SwitchedFromModel = from;
                context.CurrentModel = context.Model!.Fallback;
                context.Log.Add("model-switched", new { from, to = context.CurrentModel, reason = failure.Message });
                continue;
            }

            return result;
        }
    }

    private static bool CanSwitchModel(StepExecutionContext context)
        => context.SwitchedFromModel is null && context.Model?.Fallback is { Length: > 0 } fallback && fallback != context.CurrentModel;

    private async Task<ClaudeRunResult> RunOnceAsync(
        StepExecutionContext context, string instruction, string? resumeSessionId, CancellationToken cancellationToken)
    {
        var step = context.Request.Step;
        var profile = context.Model?.Profile;

        var invocation = new ClaudeInvocation
        {
            WorkingDirectory = context.WorkingDirectory,
            Instruction = instruction,
            Timeout = context.Timeout,
            Model = context.CurrentModel,
            Effort = profile?.Effort,
            MaxTurns = profile?.MaxTurns,
            AllowedTools = step.Unrestricted ? [] : context.Tools.Allowed,
            DisallowedTools = step.Unrestricted ? [] : context.Tools.Denied,
            AllowedMcpServers = step.Unrestricted ? [] : context.Tools.McpServers,
            PermissionMode = step.Unrestricted ? ClaudePermissionMode.Default : context.Tools.PermissionMode,
            Unrestricted = step.Unrestricted,
            AppendSystemPrompt = StepResultContract.BuildSystemPrompt(context.ReturnFields),
            ResumeSessionId = resumeSessionId,
            RunId = context.Request.RunId
        };

        string? text = null;
        string? sessionId = null;
        ClaudeFailure? failure = null;
        var resultIsError = false;

        await foreach (var claudeEvent in _claude.RunAsync(invocation, cancellationToken))
        {
            switch (claudeEvent)
            {
                case ClaudeStarted started:
                    context.Log.Add("started", new { model = invocation.Model, unrestricted = started.Unrestricted, resumed = resumeSessionId is not null });
                    break;

                case ClaudeToolUse tool:
                    context.Log.Add("tool-use", new { tool.ToolName, tool.Target, input = tool.InputJson });
                    TrackEdit(context, tool);
                    break;

                case ClaudeToolDenied denied:
                    context.BlockedActions.Add(new BlockedAction(denied.ToolName, denied.Target));
                    context.Log.Add("blocked", new { denied.ToolName, denied.Target });
                    break;

                case ClaudeText message:
                    context.Log.Add("text", new { message.Text });
                    break;

                case ClaudeUsage usage:
                    context.AddUsage(
                        usage.DurationMs, usage.InputTokens, usage.OutputTokens, usage.CacheReadTokens, usage.CacheCreationTokens,
                        context.CostEnabled ? usage.CostUsd : null);
                    context.ReportedModel = usage.Model ?? context.ReportedModel;
                    context.Log.Add("usage", new { usage.Model, usage.DurationMs, usage.InputTokens, usage.OutputTokens, usage.Turns });
                    break;

                case ClaudeResult result:
                    text = result.Text;
                    sessionId = result.SessionId ?? sessionId;
                    resultIsError = result.IsError;
                    context.Log.Add("result", new { result.Text, result.IsError });
                    break;

                case ClaudeError error:
                    failure = error.Failure;
                    context.Log.Add("error", new { kind = error.Failure.Kind.ToString(), error.Failure.Message });
                    break;

                case ClaudeRaw raw:
                    context.Log.Add("raw", new { raw.Type, raw.Subtype, line = raw.Line.Length > 2000 ? raw.Line[..2000] : raw.Line });
                    break;
            }
        }

        context.SessionId = sessionId ?? context.SessionId;

        if (failure is not null)
            return new ClaudeRunResult(null, failure);

        if (text is null || resultIsError)
            return new ClaudeRunResult(null, new ClaudeFailure(
                ClaudeFailureKind.Unknown,
                text is null ? "O Claude Code terminou sem devolver um resultado." : "O Claude Code devolveu um erro: " + text,
                Detail: text, MaxRetries: 1));

        context.ResultText = text;
        return new ClaudeRunResult(text, null);
    }

    private static void TrackEdit(StepExecutionContext context, ClaudeToolUse tool)
    {
        if (!EditTools.Contains(tool.ToolName) || string.IsNullOrWhiteSpace(tool.Target))
            return;

        var root = Path.GetFullPath(context.WorkingDirectory);
        var full = Path.GetFullPath(Path.IsPathRooted(tool.Target) ? tool.Target : Path.Combine(root, tool.Target));
        if (full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            context.Touch(Path.GetRelativePath(root, full));
    }
}
