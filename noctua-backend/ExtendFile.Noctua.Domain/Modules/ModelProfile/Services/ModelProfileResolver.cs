using ErrorOr;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.ModelProfile.Services;

/// <summary>
/// Serviço de domínio puro (sem I/O): escolhe o perfil de uma etapa na ordem etapa → automação → padrão da
/// instância (RN-M02) e protege contra modelo que o Claude Code não aceita mais (RN-M05).
/// </summary>
public static class ModelProfileResolver
{
    public const string UnavailableModelWarning = "modelo indisponível ou trocado pelo reserva";

    /// <param name="isAccepted">
    /// Diz se o Claude Code aceita o modelo agora. Nulo: todos são considerados aceitos (a validação real
    /// é o teste sob demanda, RN-M03).
    /// </param>
    public static ErrorOr<ResolvedModel> Resolve(
        ModelProfileAggregate? stepProfile,
        ModelProfileAggregate? automationProfile,
        ModelProfileAggregate? defaultProfile,
        Func<string, bool>? isAccepted = null)
    {
        var profile = stepProfile ?? automationProfile ?? defaultProfile;
        if (profile is null)
            return ModelProfileErrors.NoDefault;

        isAccepted ??= _ => true;

        if (isAccepted(profile.Model))
            return new ResolvedModel(profile, profile.Model, profile.FallbackModel, Warning: null);

        // O modelo principal deixou de existir: a automação segue ativa com o reserva ou, sem ele, com o do padrão.
        if (profile.FallbackModel is not null && isAccepted(profile.FallbackModel))
            return new ResolvedModel(profile, profile.FallbackModel, Fallback: null, UnavailableModelWarning);

        if (defaultProfile is not null && defaultProfile.Id != profile.Id)
            return new ResolvedModel(profile, defaultProfile.Model, Fallback: null, UnavailableModelWarning);

        // Já era o padrão (ou não há padrão distinto): nada melhor a oferecer, segue com o próprio modelo e avisa.
        return new ResolvedModel(profile, profile.Model, profile.FallbackModel, UnavailableModelWarning);
    }
}
