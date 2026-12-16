using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.PauseAutomation;

public class PauseAutomationUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly IClock _clock;
    private readonly RunCancellationService _runCancellation;

    public PauseAutomationUseCase(
        IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, IClock clock, RunCancellationService runCancellation)
    {
        _runCancellation = runCancellation;
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(Guid id, bool cancelRunning = false, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var result = automation.Pause(_clock.UtcNow);
        if (result.IsError)
            return result.Errors;

        // Com execução não final, o usuário escolhe: deixar terminar (padrão) ou cancelar (RN-A07).
        var running = new List<Guid>();
        if (cancelRunning)
        {
            foreach (var run in await _unitOfWork.RunRepository.ListActiveByAutomationAsync(id, includeTests: true, cancellationToken))
            {
                var cancelled = _runCancellation.Cancel(run, "automação pausada pelo usuário");
                if (!cancelled.IsError && cancelled.Value)
                    running.Add(run.Id);
            }
        }

        await _unitOfWork.CommitAsync(cancellationToken);
        _runCancellation.Signal(running);

        var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
        return AutomationResponse.From(automation, automation.GetActivationProblems(context));
    }
}
