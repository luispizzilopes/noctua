using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.GetWorkspace;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Queries.GetWorkspace;

public class GetWorkspaceQueryHandler : IRequestHandler<GetWorkspaceQuery, ErrorOr<WorkspaceResponse>>
{
    private readonly GetWorkspaceUseCase _getWorkspaceUseCase;

    public GetWorkspaceQueryHandler(GetWorkspaceUseCase getWorkspaceUseCase)
    {
        _getWorkspaceUseCase = getWorkspaceUseCase;
    }

    public Task<ErrorOr<WorkspaceResponse>> Handle(GetWorkspaceQuery query, CancellationToken cancellationToken)
        => _getWorkspaceUseCase.ExecuteAsync(query.Id, cancellationToken);
}
