using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.InspectWorkspacePath;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Queries.InspectWorkspacePath;

public class InspectWorkspacePathQueryHandler : IRequestHandler<InspectWorkspacePathQuery, ErrorOr<WorkspacePathInfoResponse>>
{
    private readonly InspectWorkspacePathUseCase _useCase;

    public InspectWorkspacePathQueryHandler(InspectWorkspacePathUseCase useCase) => _useCase = useCase;

    public Task<ErrorOr<WorkspacePathInfoResponse>> Handle(InspectWorkspacePathQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Path, cancellationToken);
}
