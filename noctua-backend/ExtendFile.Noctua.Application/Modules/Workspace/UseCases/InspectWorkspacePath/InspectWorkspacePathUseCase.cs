using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.Workspace.UseCases.InspectWorkspacePath;

/// <summary>Confere a pasta com as mesmas regras do cadastro, sem gravar nada: com <c>.git</c> ela é um repositório.</summary>
public class InspectWorkspacePathUseCase : IUseCase
{
    private readonly WorkspacePathInspector _inspector;

    public InspectWorkspacePathUseCase(WorkspacePathInspector inspector) => _inspector = inspector;

    public async Task<ErrorOr<WorkspacePathInfoResponse>> ExecuteAsync(string path, CancellationToken cancellationToken = default)
    {
        var inspected = await _inspector.InspectAsync(path, cancellationToken);
        if (inspected.IsError)
            return inspected.Errors;

        var git = inspected.Value.Git;
        return new WorkspacePathInfoResponse(
            inspected.Value.CanonicalPath,
            Path.GetFileName(inspected.Value.CanonicalPath.TrimEnd('/', '\\')),
            git.IsRepository ? WorkspaceKind.Repository : WorkspaceKind.Folder,
            git.IsRepository ? git.DefaultBranch : null,
            git.Branches);
    }
}
