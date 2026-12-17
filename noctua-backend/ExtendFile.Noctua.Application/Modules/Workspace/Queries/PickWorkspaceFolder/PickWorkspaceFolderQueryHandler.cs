using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.PickWorkspaceFolder;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Queries.PickWorkspaceFolder;

public class PickWorkspaceFolderQueryHandler : IRequestHandler<PickWorkspaceFolderQuery, ErrorOr<PickedFolderResponse>>
{
    private readonly PickWorkspaceFolderUseCase _useCase;

    public PickWorkspaceFolderQueryHandler(PickWorkspaceFolderUseCase useCase) => _useCase = useCase;

    public Task<ErrorOr<PickedFolderResponse>> Handle(PickWorkspaceFolderQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
