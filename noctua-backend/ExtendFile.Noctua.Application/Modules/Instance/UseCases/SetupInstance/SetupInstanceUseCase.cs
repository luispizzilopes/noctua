using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Instance.Constants;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.SetupInstance;

public class SetupInstanceUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAccessTokenGenerator _tokenGenerator;
    private readonly IClock _clock;

    public SetupInstanceUseCase(IUnitOfWork unitOfWork, IAccessTokenGenerator tokenGenerator, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _tokenGenerator = tokenGenerator;
        _clock = clock;
    }

    public async Task<ErrorOr<AccessTokenResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (await _unitOfWork.AccessTokenRepository.ExistsActiveAsync(cancellationToken))
            return AccessTokenErrors.AlreadyConfigured;

        var generated = _tokenGenerator.Generate();
        var token = AccessToken.Issue(generated.Hash, _clock.UtcNow);
        if (token.IsError)
            return token.Errors;

        // Alterar as configurações no mesmo commit faz duas configurações simultâneas colidirem na
        // versão do agregado: a perdedora é repetida, encontra o token e responde 409.
        var settings = await _unitOfWork.InstanceSettingsRepository.GetAsync(cancellationToken);
        settings.CompleteSetup(TimeZoneInfo.Local.Id, _clock.UtcNow);

        await _unitOfWork.AccessTokenRepository.AddAsync(token.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return new AccessTokenResponse(generated.Token);
    }
}
