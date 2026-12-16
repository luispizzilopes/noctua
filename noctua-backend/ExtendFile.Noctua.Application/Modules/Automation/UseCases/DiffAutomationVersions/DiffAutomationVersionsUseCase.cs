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

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.DiffAutomationVersions;

public class DiffAutomationVersionsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public DiffAutomationVersionsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<IReadOnlyList<DiffEntry>>> ExecuteAsync(Guid id, int from, int to, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var older = await _unitOfWork.AutomationRepository.GetVersionAsync(id, from, cancellationToken);
        var newer = await _unitOfWork.AutomationRepository.GetVersionAsync(id, to, cancellationToken);
        if (older is null || newer is null)
            return AutomationErrors.VersionNotFound;

        var olderDocument = AutomationSnapshots.Deserialize(older.SnapshotJson);
        if (olderDocument.IsError)
            return olderDocument.Errors;
        var newerDocument = AutomationSnapshots.Deserialize(newer.SnapshotJson);
        if (newerDocument.IsError)
            return newerDocument.Errors;

        return AutomationDiff.Compute(olderDocument.Value, newerDocument.Value).ToList();
    }
}
