using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Application.Modules.Workspace.UseCases.DeleteWorkspace;

public class DeleteWorkspaceUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IWorkspaceUsageChecker _usageChecker;

    public DeleteWorkspaceUseCase(IUnitOfWork unitOfWork, IWorkspaceUsageChecker usageChecker)
    {
        _unitOfWork = unitOfWork;
        _usageChecker = usageChecker;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var workspace = await _unitOfWork.WorkspaceRepository.GetByIdAsync(id, cancellationToken);
        if (workspace is null)
            return WorkspaceErrors.NotFound;

        var automations = await _usageChecker.GetActiveAutomationNamesAsync(id, cancellationToken);
        if (automations.Count > 0)
            return WorkspaceErrors.InUse(automations);

        _unitOfWork.WorkspaceRepository.Remove(workspace);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
