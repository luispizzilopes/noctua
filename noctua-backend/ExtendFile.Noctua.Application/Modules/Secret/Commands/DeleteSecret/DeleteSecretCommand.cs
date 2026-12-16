using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Commands.DeleteSecret;

public record DeleteSecretCommand(string Name) : IRequest<ErrorOr<Deleted>>;
