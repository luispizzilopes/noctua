using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Queries.GetSecret;

public record GetSecretQuery(string Name) : IRequest<ErrorOr<SecretResponse>>;
