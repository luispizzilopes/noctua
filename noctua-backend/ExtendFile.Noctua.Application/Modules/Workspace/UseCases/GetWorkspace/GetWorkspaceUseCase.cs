using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Application.Modules.Workspace.UseCases.GetWorkspace;

public class GetWorkspaceUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPathResolver _pathResolver;

    public GetWorkspaceUseCase(IUnitOfWork unitOfWork, IPathResolver pathResolver)
    {
        _unitOfWork = unitOfWork;
        _pathResolver = pathResolver;
    }

    public async Task<ErrorOr<WorkspaceResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var workspace = await _unitOfWork.WorkspaceRepository.GetByIdAsync(id, cancellationToken);
        if (workspace is null)
            return WorkspaceErrors.NotFound;

        return WorkspaceResponse.From(workspace, _pathResolver.IsAccessible(workspace.Path));
    }
}
