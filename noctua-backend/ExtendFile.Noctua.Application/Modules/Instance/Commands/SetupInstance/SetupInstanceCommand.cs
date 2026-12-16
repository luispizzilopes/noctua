using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.SetupInstance;

public record SetupInstanceCommand : IRequest<ErrorOr<AccessTokenResponse>>;
