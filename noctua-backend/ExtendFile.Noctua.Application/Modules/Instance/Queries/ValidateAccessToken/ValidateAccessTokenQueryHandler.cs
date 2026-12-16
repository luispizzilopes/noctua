using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.ValidateAccessToken;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.ValidateAccessToken;

public class ValidateAccessTokenQueryHandler : IRequestHandler<ValidateAccessTokenQuery, ErrorOr<Success>>
{
    private readonly ValidateAccessTokenUseCase _validateAccessTokenUseCase;

    public ValidateAccessTokenQueryHandler(ValidateAccessTokenUseCase validateAccessTokenUseCase)
    {
        _validateAccessTokenUseCase = validateAccessTokenUseCase;
    }

    public Task<ErrorOr<Success>> Handle(ValidateAccessTokenQuery query, CancellationToken cancellationToken)
        => _validateAccessTokenUseCase.ExecuteAsync(query.Token, cancellationToken);
}
