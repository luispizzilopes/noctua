using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>Chama o Claude Code com a instrução, o tempo máximo e as permissões; qualquer falha encerra a etapa traduzida (RN-E05, RN-E06).</summary>
public sealed class InvokeClaudeStep : IStepPipelineStep
{
    private readonly ClaudeStepRunner _runner;
    private readonly IClaudeCodeRunner _claude;
    private readonly IClock _clock;

    public InvokeClaudeStep(ClaudeStepRunner runner, IClaudeCodeRunner claude, IClock clock)
    {
        _runner = runner;
        _claude = claude;
        _clock = clock;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        // Custo estimado só faz sentido com chave de API; na conta, o consumo é só de tokens (RN-M06).
        var status = await _claude.GetStatusAsync(cancellationToken);
        context.CostEnabled = !status.IsError && status.Value.AccessMode == ClaudeAccessMode.ApiKey;

        var result = await _runner.RunAsync(context, context.Instruction, resumeSessionId: null, cancellationToken);
        return result.Failure is { } failure ? StepFailures.FromClaude(context, failure, _clock.UtcNow) : null;
    }
}
