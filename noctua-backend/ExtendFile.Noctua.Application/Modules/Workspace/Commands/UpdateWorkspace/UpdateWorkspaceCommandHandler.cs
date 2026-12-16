using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.UpdateWorkspace;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Commands.UpdateWorkspace;

public class UpdateWorkspaceCommandHandler : IRequestHandler<UpdateWorkspaceCommand, ErrorOr<WorkspaceResponse>>
{
    private readonly UpdateWorkspaceUseCase _updateWorkspaceUseCase;

    public UpdateWorkspaceCommandHandler(UpdateWorkspaceUseCase updateWorkspaceUseCase)
    {
        _updateWorkspaceUseCase = updateWorkspaceUseCase;
    }

    public Task<ErrorOr<WorkspaceResponse>> Handle(UpdateWorkspaceCommand command, CancellationToken cancellationToken)
        => _updateWorkspaceUseCase.ExecuteAsync(command.Id, command.Request, cancellationToken);
}
