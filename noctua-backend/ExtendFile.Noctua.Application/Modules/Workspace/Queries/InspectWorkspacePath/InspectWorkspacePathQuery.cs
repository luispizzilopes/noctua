using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Queries.InspectWorkspacePath;

public record InspectWorkspacePathQuery(string Path) : IRequest<ErrorOr<WorkspacePathInfoResponse>>;
