using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Instance.Constants;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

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

    public async Task<ErrorOr<AccessTokenResponse>> ExecuteAsync(bool joinExisting, CancellationToken cancellationToken = default)
    {
        var configured = await _unitOfWork.AccessTokenRepository.ExistsActiveAsync(cancellationToken);
        if (configured && !joinExisting)
            return AccessTokenErrors.AlreadyConfigured;

        var generated = _tokenGenerator.Generate();
        var token = AccessToken.Issue(generated.Hash, _clock.UtcNow);
        if (token.IsError)
            return token.Errors;

        if (!configured)
        {
            // Alterar as configurações no mesmo commit faz duas configurações simultâneas colidirem na
            // versão do agregado: a perdedora é repetida, encontra o token e responde 409.
            var settings = await _unitOfWork.InstanceSettingsRepository.GetAsync(cancellationToken);
            settings.CompleteSetup(TimeZoneInfo.Local.Id, _clock.UtcNow);

            // Perfis iniciais só na primeira configuração: refazê-la após redefinir o token não recria perfis excluídos.
            if (settings.DefaultModelProfileId is null)
            {
                var defaultProfile = await SeedModelProfilesAsync(cancellationToken);
                settings.SetDefaultModelProfile(defaultProfile.Id);
            }
        }

        await _unitOfWork.AccessTokenRepository.AddAsync(token.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return new AccessTokenResponse(generated.Token);
    }

    /// <summary>Cria "Rápido", "Equilibrado" e "Profundo" (RN-M01) e devolve o "Equilibrado", o padrão da instância.</summary>
    private async Task<ModelProfileAggregate> SeedModelProfilesAsync(CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var fast = ModelProfileAggregate.Create("Rápido", null, "haiku", ClaudeEffort.Low, 15, null, now).Value;
        var balanced = ModelProfileAggregate.Create("Equilibrado", null, "sonnet", ClaudeEffort.Medium, 30, null, now).Value;
        var deep = ModelProfileAggregate.Create("Profundo", null, "opus", ClaudeEffort.High, 60, "sonnet", now).Value;

        foreach (var profile in new[] { fast, balanced, deep })
            await _unitOfWork.ModelProfileRepository.AddAsync(profile, cancellationToken);

        return balanced;
    }
}
