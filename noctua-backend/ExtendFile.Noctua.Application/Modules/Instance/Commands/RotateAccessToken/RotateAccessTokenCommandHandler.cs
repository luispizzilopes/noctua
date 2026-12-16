using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.RotateAccessToken;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.RotateAccessToken;

public class RotateAccessTokenCommandHandler : IRequestHandler<RotateAccessTokenCommand, ErrorOr<AccessTokenResponse>>
{
    private readonly RotateAccessTokenUseCase _rotateAccessTokenUseCase;

    public RotateAccessTokenCommandHandler(RotateAccessTokenUseCase rotateAccessTokenUseCase)
    {
        _rotateAccessTokenUseCase = rotateAccessTokenUseCase;
    }

    public Task<ErrorOr<AccessTokenResponse>> Handle(RotateAccessTokenCommand command, CancellationToken cancellationToken)
        => _rotateAccessTokenUseCase.ExecuteAsync(cancellationToken);
}
