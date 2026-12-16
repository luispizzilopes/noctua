using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>
/// Lê o bloco <c>noctua-result</c> e confere campos, tipos e faixas. Retorno fora do formato gera até 2 correções na
/// mesma conversa (<c>--resume</c>, sem refazer o trabalho); persistindo, a etapa falha com "retorno inválido" (RN-S12, RN-S13).
/// </summary>
public sealed class ValidateOutputStep : IStepPipelineStep
{
    public const int MaxCorrections = 2;

    private readonly ClaudeStepRunner _runner;
    private readonly IClock _clock;

    public ValidateOutputStep(ClaudeStepRunner runner, IClock clock)
    {
        _runner = runner;
        _clock = clock;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var text = context.ResultText ?? string.Empty;

        for (var correction = 0; ; correction++)
        {
            var (result, problems) = StepResultContract.Parse(text, context.ReturnFields, context.RequireFields);
            if (result is not null)
            {
                context.Result = result;
                if (result.ReportedFailure)
                    return StepFailures.Configuration(context, "A etapa informou falha: " + (result.Summary.Length > 0 ? result.Summary : "sem detalhes."));
                return null;
            }

            context.Log.Add("invalid-result", new { problems, correction });

            if (correction >= MaxCorrections || context.SessionId is null)
                return StepFailures.Failed(context, new StepFailure(
                    FailureKind.InvalidOutput,
                    $"Retorno inválido depois de {correction + 1} tentativa(s): {string.Join(" ", problems)}"));

            var fixedResult = await _runner.RunAsync(
                context, StepResultContract.CorrectionMessage(problems), context.SessionId, cancellationToken);
            if (fixedResult.Failure is { } failure)
                return StepFailures.FromClaude(context, failure, _clock.UtcNow);

            text = fixedResult.Text ?? string.Empty;
        }
    }
}
