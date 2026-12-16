using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.ResetAccessToken;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.ResetAccessToken;

public class ResetAccessTokenCommandHandler : IRequestHandler<ResetAccessTokenCommand, ErrorOr<int>>
{
    private readonly ResetAccessTokenUseCase _resetAccessTokenUseCase;

    public ResetAccessTokenCommandHandler(ResetAccessTokenUseCase resetAccessTokenUseCase)
    {
        _resetAccessTokenUseCase = resetAccessTokenUseCase;
    }

    public Task<ErrorOr<int>> Handle(ResetAccessTokenCommand command, CancellationToken cancellationToken)
        => _resetAccessTokenUseCase.ExecuteAsync(cancellationToken);
}
