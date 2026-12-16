using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.ListWorkspaces;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Queries.ListWorkspaces;

public class ListWorkspacesQueryHandler : IRequestHandler<ListWorkspacesQuery, ErrorOr<PaginedResult<WorkspaceResponse>>>
{
    private readonly ListWorkspacesUseCase _listWorkspacesUseCase;

    public ListWorkspacesQueryHandler(ListWorkspacesUseCase listWorkspacesUseCase)
    {
        _listWorkspacesUseCase = listWorkspacesUseCase;
    }

    public Task<ErrorOr<PaginedResult<WorkspaceResponse>>> Handle(ListWorkspacesQuery query, CancellationToken cancellationToken)
        => _listWorkspacesUseCase.ExecuteAsync(query.Pagination, cancellationToken);
}
