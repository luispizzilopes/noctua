using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>Executor provisório até add-step-execution: toda etapa falha com erro de configuração, sem nova tentativa.</summary>
public class NotImplementedStepExecutor : IStepExecutor
{
    public Task<StepOutcome> ExecuteAsync(StepExecutionRequest request, CancellationToken cancellationToken)
        => Task.FromResult(StepOutcome.Failed(new StepFailure(
            FailureKind.Configuration, "A execução de etapas ainda não está disponível nesta versão do Noctua.")));
}
