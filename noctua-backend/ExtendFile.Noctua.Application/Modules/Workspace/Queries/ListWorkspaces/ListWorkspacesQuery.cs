using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Queries.ListWorkspaces;

public record ListWorkspacesQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<WorkspaceResponse>>>;
