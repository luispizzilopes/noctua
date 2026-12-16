using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Requests.UpdateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Commands.UpdateWorkspace;

public record UpdateWorkspaceCommand(Guid Id, UpdateWorkspaceRequest Request) : IRequest<ErrorOr<WorkspaceResponse>>;
