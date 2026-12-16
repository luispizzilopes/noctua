using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.UseCases.DeleteSecret;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.DeleteSecret;

public class DeleteSecretCommandHandler : IRequestHandler<DeleteSecretCommand, ErrorOr<Deleted>>
{
    private readonly DeleteSecretUseCase _deleteSecretUseCase;

    public DeleteSecretCommandHandler(DeleteSecretUseCase deleteSecretUseCase)
    {
        _deleteSecretUseCase = deleteSecretUseCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteSecretCommand command, CancellationToken cancellationToken)
        => _deleteSecretUseCase.ExecuteAsync(command.Name, cancellationToken);
}
