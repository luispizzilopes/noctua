using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.UnarchiveAutomation;

public class UnarchiveAutomationUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly IClock _clock;

    public UnarchiveAutomationUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var result = automation.Unarchive(_clock.UtcNow);
        if (result.IsError)
            return result.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
        return AutomationResponse.From(automation, automation.GetActivationProblems(context));
    }
}
