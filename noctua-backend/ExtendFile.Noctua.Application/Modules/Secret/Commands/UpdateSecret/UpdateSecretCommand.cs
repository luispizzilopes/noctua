using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Requests.UpdateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.UpdateSecret;

public record UpdateSecretCommand(string Name, UpdateSecretRequest Request) : IRequest<ErrorOr<SecretResponse>>;
