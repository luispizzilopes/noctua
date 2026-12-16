using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.CreateWorkspace;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Commands.CreateWorkspace;

public class CreateWorkspaceCommandHandler : IRequestHandler<CreateWorkspaceCommand, ErrorOr<WorkspaceResponse>>
{
    private readonly CreateWorkspaceUseCase _createWorkspaceUseCase;

    public CreateWorkspaceCommandHandler(CreateWorkspaceUseCase createWorkspaceUseCase)
    {
        _createWorkspaceUseCase = createWorkspaceUseCase;
    }

    public Task<ErrorOr<WorkspaceResponse>> Handle(CreateWorkspaceCommand command, CancellationToken cancellationToken)
        => _createWorkspaceUseCase.ExecuteAsync(command.Request, cancellationToken);
}
