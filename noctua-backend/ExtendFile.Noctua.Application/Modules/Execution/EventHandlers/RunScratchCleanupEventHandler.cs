using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>
/// Execução em estado final: apaga a pasta temporária e as anotações dela (RN-P03). Os artefatos já foram copiados para a
/// área de artefatos ao fim de cada etapa e ficam.
/// </summary>
public class RunScratchCleanupEventHandler : INotificationHandler<RunFinished>
{
    private readonly IRunScratch _scratch;

    public RunScratchCleanupEventHandler(IRunScratch scratch)
    {
        _scratch = scratch;
    }

    public Task Handle(RunFinished notification, CancellationToken cancellationToken)
    {
        _scratch.Cleanup(notification.RunId);
        return Task.CompletedTask;
    }
}
