using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Workspace.Requests.CreateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Application.Modules.Workspace.UseCases.CreateWorkspace;

public class CreateWorkspaceUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly WorkspacePathInspector _inspector;
    private readonly IClock _clock;

    public CreateWorkspaceUseCase(IUnitOfWork unitOfWork, WorkspacePathInspector inspector, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _inspector = inspector;
        _clock = clock;
    }

    public async Task<ErrorOr<WorkspaceResponse>> ExecuteAsync(CreateWorkspaceRequest request, CancellationToken cancellationToken = default)
    {
        // Erros de entrada (400) antes dos conflitos (409).
        var inspected = await _inspector.InspectAsync(request.Path, cancellationToken);
        if (inspected.IsError)
            return inspected.Errors;

        var kind = WorkspacePathInspector.ResolveKind(inspected.Value.Git, request.BaseBranch);
        if (kind.IsError)
            return kind.Errors;

        var name = request.Name.Trim();
        if (await _unitOfWork.WorkspaceRepository.ExistsByNameAsync(name, null, cancellationToken))
            return WorkspaceErrors.NameInUse;
        if (await _unitOfWork.WorkspaceRepository.ExistsByPathAsync(inspected.Value.CanonicalPath, null, cancellationToken))
            return WorkspaceErrors.PathInUse;

        var workspace = WorkspaceAggregate.Create(
            name,
            inspected.Value.CanonicalPath,
            request.Description,
            kind.Value.Kind,
            kind.Value.BaseBranch,
            request.LocalChangesPolicy ?? LocalChangesPolicy.IsolatedCopy,
            _clock.UtcNow);
        if (workspace.IsError)
            return workspace.Errors;

        await _unitOfWork.WorkspaceRepository.AddAsync(workspace.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return WorkspaceResponse.From(workspace.Value, available: true);
    }
}
