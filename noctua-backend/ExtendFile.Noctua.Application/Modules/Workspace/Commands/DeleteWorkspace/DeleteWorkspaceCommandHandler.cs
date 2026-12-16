using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.DeleteWorkspace;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Commands.DeleteWorkspace;

public class DeleteWorkspaceCommandHandler : IRequestHandler<DeleteWorkspaceCommand, ErrorOr<Deleted>>
{
    private readonly DeleteWorkspaceUseCase _deleteWorkspaceUseCase;

    public DeleteWorkspaceCommandHandler(DeleteWorkspaceUseCase deleteWorkspaceUseCase)
    {
        _deleteWorkspaceUseCase = deleteWorkspaceUseCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteWorkspaceCommand command, CancellationToken cancellationToken)
        => _deleteWorkspaceUseCase.ExecuteAsync(command.Id, cancellationToken);
}
