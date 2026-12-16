using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.Application.Modules.Secret.UseCases.UpdateSecret;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.UpdateSecret;

public class UpdateSecretCommandHandler : IRequestHandler<UpdateSecretCommand, ErrorOr<SecretResponse>>
{
    private readonly UpdateSecretUseCase _updateSecretUseCase;

    public UpdateSecretCommandHandler(UpdateSecretUseCase updateSecretUseCase)
    {
        _updateSecretUseCase = updateSecretUseCase;
    }

    public Task<ErrorOr<SecretResponse>> Handle(UpdateSecretCommand command, CancellationToken cancellationToken)
        => _updateSecretUseCase.ExecuteAsync(command.Name, command.Request, cancellationToken);
}
