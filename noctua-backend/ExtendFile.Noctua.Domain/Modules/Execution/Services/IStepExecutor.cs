namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// Roda uma etapa e devolve o resultado (implementado em add-step-execution). Falhas viram <see cref="StepOutcome"/>, não
/// exceção; o cancelamento chega pelo token e volta como <see cref="StepOutcomeKind.Cancelled"/>.
/// </summary>
public interface IStepExecutor
{
    Task<StepOutcome> ExecuteAsync(StepExecutionRequest request, CancellationToken cancellationToken);
}
