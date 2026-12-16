using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Requests.CreateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Commands.CreateWorkspace;

public record CreateWorkspaceCommand(CreateWorkspaceRequest Request) : IRequest<ErrorOr<WorkspaceResponse>>;
