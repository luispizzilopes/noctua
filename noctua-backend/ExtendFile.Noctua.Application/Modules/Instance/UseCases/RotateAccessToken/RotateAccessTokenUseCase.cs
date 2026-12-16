using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Instance.Constants;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.RotateAccessToken;

public class RotateAccessTokenUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAccessTokenGenerator _tokenGenerator;
    private readonly IClock _clock;

    public RotateAccessTokenUseCase(IUnitOfWork unitOfWork, IAccessTokenGenerator tokenGenerator, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _tokenGenerator = tokenGenerator;
        _clock = clock;
    }

    public async Task<ErrorOr<AccessTokenResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var current = await _unitOfWork.AccessTokenRepository.GetActiveAsync(cancellationToken);
        if (current is null)
            return AccessTokenErrors.NotConfigured;

        var revoked = current.Revoke(_clock.UtcNow);
        if (revoked.IsError)
            return revoked.Errors;

        var generated = _tokenGenerator.Generate();
        var token = AccessToken.Issue(generated.Hash, _clock.UtcNow);
        if (token.IsError)
            return token.Errors;

        await _unitOfWork.AccessTokenRepository.AddAsync(token.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return new AccessTokenResponse(generated.Token);
    }
}
