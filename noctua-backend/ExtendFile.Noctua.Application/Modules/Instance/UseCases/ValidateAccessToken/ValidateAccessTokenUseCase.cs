using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Instance.Constants;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.ValidateAccessToken;

public class ValidateAccessTokenUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAccessTokenGenerator _tokenGenerator;

    public ValidateAccessTokenUseCase(IUnitOfWork unitOfWork, IAccessTokenGenerator tokenGenerator)
    {
        _unitOfWork = unitOfWork;
        _tokenGenerator = tokenGenerator;
    }

    public async Task<ErrorOr<Success>> ExecuteAsync(string token, CancellationToken cancellationToken = default)
    {
        if (!AccessToken.LooksLikeToken(token))
            return AccessTokenErrors.Invalid;

        // Consulta o banco a cada chamada de propósito: revogar ou redefinir o token vale na hora.
        var active = await _unitOfWork.AccessTokenRepository.ListActiveAsync(cancellationToken);
        var hash = _tokenGenerator.Hash(token);
        if (!active.Any(candidate => candidate.Matches(hash)))
            return AccessTokenErrors.Invalid;

        return Result.Success;
    }
}
