namespace ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateCallbackSettings;

/// <summary>Só esquema, host e porta na URL pública; limites dentro das faixas seguras (RN-H36, RN-H37).</summary>
public record UpdateCallbackSettingsRequest(
    string? PublicBaseUrl, int MaxBodyBytes, int MaxPerTokenPerMinute, int MaxPerOriginPerMinute, int DefaultDeadlineMinutes, int MaxDeadlineMinutes);
