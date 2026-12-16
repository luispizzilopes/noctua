using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Requests.CreateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.CreateSecret;

public record CreateSecretCommand(CreateSecretRequest Request) : IRequest<ErrorOr<SecretResponse>>;
