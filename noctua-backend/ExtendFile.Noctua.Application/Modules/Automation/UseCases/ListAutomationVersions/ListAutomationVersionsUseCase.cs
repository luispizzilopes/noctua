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

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.ListAutomationVersions;

public class ListAutomationVersionsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListAutomationVersionsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<IReadOnlyList<AutomationVersionResponse>>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var versions = await _unitOfWork.AutomationRepository.ListVersionsAsync(id, cancellationToken);
        return versions.Select(v => AutomationVersionResponse.From(v, automation.CurrentVersion)).ToList();
    }
}
