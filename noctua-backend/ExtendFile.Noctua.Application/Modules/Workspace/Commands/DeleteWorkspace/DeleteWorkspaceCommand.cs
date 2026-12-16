using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Commands.DeleteWorkspace;

public record DeleteWorkspaceCommand(Guid Id) : IRequest<ErrorOr<Deleted>>;
