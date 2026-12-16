using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.Application.Modules.Secret.UseCases.CreateSecret;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.CreateSecret;

public class CreateSecretCommandHandler : IRequestHandler<CreateSecretCommand, ErrorOr<SecretResponse>>
{
    private readonly CreateSecretUseCase _createSecretUseCase;

    public CreateSecretCommandHandler(CreateSecretUseCase createSecretUseCase)
    {
        _createSecretUseCase = createSecretUseCase;
    }

    public Task<ErrorOr<SecretResponse>> Handle(CreateSecretCommand command, CancellationToken cancellationToken)
        => _createSecretUseCase.ExecuteAsync(command.Request, cancellationToken);
}
