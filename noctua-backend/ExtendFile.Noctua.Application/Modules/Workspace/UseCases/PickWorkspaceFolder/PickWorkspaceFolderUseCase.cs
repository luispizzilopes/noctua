using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Application.Modules.Workspace.UseCases.PickWorkspaceFolder;

public class PickWorkspaceFolderUseCase : IUseCase
{
    private readonly IFolderPicker _picker;

    public PickWorkspaceFolderUseCase(IFolderPicker picker) => _picker = picker;

    public async Task<ErrorOr<PickedFolderResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var picked = await _picker.PickAsync(cancellationToken);
        if (picked.IsError)
            return picked.Errors;

        return new PickedFolderResponse(picked.Value);
    }
}
