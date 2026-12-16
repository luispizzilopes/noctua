using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Workspace.Requests.UpdateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Application.Modules.Workspace.UseCases.UpdateWorkspace;

public class UpdateWorkspaceUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly WorkspacePathInspector _inspector;
    private readonly IClock _clock;

    public UpdateWorkspaceUseCase(IUnitOfWork unitOfWork, WorkspacePathInspector inspector, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _inspector = inspector;
        _clock = clock;
    }

    public async Task<ErrorOr<WorkspaceResponse>> ExecuteAsync(Guid id, UpdateWorkspaceRequest request, CancellationToken cancellationToken = default)
    {
        var workspace = await _unitOfWork.WorkspaceRepository.GetByIdAsync(id, cancellationToken);
        if (workspace is null)
            return WorkspaceErrors.NotFound;

        // O caminho é conferido por inteiro a cada edição (pasta sensível, existência, git), como no cadastro.
        var inspected = await _inspector.InspectAsync(request.Path, cancellationToken);
        if (inspected.IsError)
            return inspected.Errors;

        var kind = WorkspacePathInspector.ResolveKind(inspected.Value.Git, request.BaseBranch);
        if (kind.IsError)
            return kind.Errors;

        var name = request.Name.Trim();
        if (await _unitOfWork.WorkspaceRepository.ExistsByNameAsync(name, id, cancellationToken))
            return WorkspaceErrors.NameInUse;
        if (await _unitOfWork.WorkspaceRepository.ExistsByPathAsync(inspected.Value.CanonicalPath, id, cancellationToken))
            return WorkspaceErrors.PathInUse;

        var updated = workspace.Update(
            name,
            inspected.Value.CanonicalPath,
            request.Description,
            kind.Value.Kind,
            kind.Value.BaseBranch,
            request.LocalChangesPolicy ?? workspace.LocalChangesPolicy,
            _clock.UtcNow);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        return WorkspaceResponse.From(workspace, available: true);
    }
}
