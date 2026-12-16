using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Queries.GetWorkspace;

public record GetWorkspaceQuery(Guid Id) : IRequest<ErrorOr<WorkspaceResponse>>;
