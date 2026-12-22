using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Settings.Responses;

/// <summary>URL pública base e limites do callback das etapas HTTP (RN-H36, RN-H37).</summary>
/// <param name="PublicBaseUrl">Nula: o endereço de callback é o local e serviços externos não o alcançam.</param>
/// <param name="LocalBaseUrl">O endereço usado enquanto não há URL pública; só para exibir o exemplo.</param>
public record CallbackSettingsResponse(
    string? PublicBaseUrl, string LocalBaseUrl, int MaxBodyBytes, int MaxPerTokenPerMinute, int MaxPerOriginPerMinute,
    int DefaultDeadlineMinutes, int MaxDeadlineMinutes)
{
    public static CallbackSettingsResponse From(CallbackSettings settings, string localBaseUrl) => new(
        settings.PublicBaseUrl, localBaseUrl, settings.MaxBodyBytes, settings.MaxPerTokenPerMinute, settings.MaxPerOriginPerMinute,
        settings.DefaultDeadlineMinutes, settings.MaxDeadlineMinutes);
}
