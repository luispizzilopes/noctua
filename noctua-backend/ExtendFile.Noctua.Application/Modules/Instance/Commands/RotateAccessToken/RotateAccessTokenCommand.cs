using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.RotateAccessToken;

public record RotateAccessTokenCommand : IRequest<ErrorOr<AccessTokenResponse>>;
