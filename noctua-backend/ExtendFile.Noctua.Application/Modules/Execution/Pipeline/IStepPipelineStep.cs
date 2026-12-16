using ExtendFile.Noctua.Domain.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

/// <summary>
/// Um passo do pipeline de uma etapa. Devolve <c>null</c> para seguir ao próximo passo ou o resultado que encerra a
/// etapa (normalmente uma falha). A ordem é a do registro na injeção de dependência.
/// </summary>
public interface IStepPipelineStep
{
    Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken);
}
