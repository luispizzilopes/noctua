using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

/// <summary>
/// Configuração do callback das etapas HTTP (RN-H36, RN-H37): a URL pública base (origem apenas, para o túnel do usuário), o
/// limite de corpo e os limites de chamadas por token e por origem. O Noctua não testa se a URL é alcançável nem gerencia túnel.
/// </summary>
public sealed record CallbackSettings(
    string? PublicBaseUrl = null,
    int MaxBodyBytes = CallbackSettings.DefaultMaxBodyBytes,
    int MaxPerTokenPerMinute = CallbackSettings.DefaultMaxPerTokenPerMinute,
    int MaxPerOriginPerMinute = CallbackSettings.DefaultMaxPerOriginPerMinute,
    int DefaultDeadlineMinutes = CallbackSettings.DefaultDeadline,
    int MaxDeadlineMinutes = CallbackSettings.DefaultMaxDeadline)
{
    public const int DefaultMaxBodyBytes = 1024 * 1024;
    public const int MaxBodyBytesMin = 1024;
    public const int MaxBodyBytesMax = 5 * 1024 * 1024;

    public const int DefaultMaxPerTokenPerMinute = 10;
    public const int MaxPerTokenPerMinuteMax = 100;
    public const int DefaultMaxPerOriginPerMinute = 60;
    public const int MaxPerOriginPerMinuteMax = 1000;

    public const int DefaultDeadline = 24 * 60;
    public const int DefaultMaxDeadline = 30 * 24 * 60;
    public const int MaxDeadlineMin = 60;

    public static CallbackSettings Default { get; } = new();

    /// <summary>Hosts onde <c>http</c> basta: o próprio computador (RN-H37).</summary>
    private static readonly string[] LocalHosts = ["localhost", "127.0.0.1", "::1", "[::1]", "noctua.internal"];

    /// <summary>Confere as faixas e normaliza a URL pública (origem em minúsculas, sem barra final); a URL vazia limpa a configuração.</summary>
    public static ErrorOr<CallbackSettings> Create(
        string? publicBaseUrl, int maxBodyBytes, int maxPerTokenPerMinute, int maxPerOriginPerMinute, int defaultDeadlineMinutes, int maxDeadlineMinutes)
    {
        var errors = new List<Error>();

        string? url = null;
        if (!string.IsNullOrWhiteSpace(publicBaseUrl))
        {
            var parsed = ParsePublicBaseUrl(publicBaseUrl);
            if (parsed.IsError)
                errors.AddRange(parsed.Errors);
            else
                url = parsed.Value;
        }

        if (maxBodyBytes is < MaxBodyBytesMin or > MaxBodyBytesMax)
            errors.Add(Error.Validation("callback.maxBodyBytes", $"O limite de corpo do callback deve estar entre 1 KB e {MaxBodyBytesMax / 1024 / 1024} MB."));
        if (maxPerTokenPerMinute is < 1 or > MaxPerTokenPerMinuteMax)
            errors.Add(Error.Validation("callback.maxPerTokenPerMinute", $"O limite por token deve estar entre 1 e {MaxPerTokenPerMinuteMax} chamadas por minuto."));
        if (maxPerOriginPerMinute is < 1 or > MaxPerOriginPerMinuteMax)
            errors.Add(Error.Validation("callback.maxPerOriginPerMinute", $"O limite por origem deve estar entre 1 e {MaxPerOriginPerMinuteMax} chamadas por minuto."));
        if (maxDeadlineMinutes is < MaxDeadlineMin or > DefaultMaxDeadline)
            errors.Add(Error.Validation("callback.maxDeadlineMinutes", "O prazo máximo da espera deve estar entre 1 hora e 30 dias."));
        if (defaultDeadlineMinutes < 1 || defaultDeadlineMinutes > Math.Max(maxDeadlineMinutes, 1))
            errors.Add(Error.Validation("callback.defaultDeadlineMinutes", "O prazo padrão da espera deve ser de pelo menos 1 minuto e não passar do prazo máximo."));

        return errors.Count > 0
            ? errors
            : new CallbackSettings(url, maxBodyBytes, maxPerTokenPerMinute, maxPerOriginPerMinute, defaultDeadlineMinutes, maxDeadlineMinutes);
    }

    /// <summary>Esquema, host e porta opcional: nada de caminho, consulta, fragmento nem credenciais; <c>https</c>, salvo <c>http</c> em host local (RN-H37).</summary>
    public static ErrorOr<string> ParsePublicBaseUrl(string text)
    {
        var raw = text.Trim();
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || string.IsNullOrEmpty(uri.Host))
            return Error.Validation("callback.publicBaseUrl", "Informe a URL pública completa, como https://abc.ngrok.app.");

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return Error.Validation("callback.publicBaseUrl", "A URL pública não pode ter usuário nem senha.");
        if (uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return Error.Validation("callback.publicBaseUrl", "Só esquema, host e porta são aceitos na URL pública: sem caminho, consulta nem fragmento.");

        var isLocal = LocalHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
        if (uri.Scheme == "http" && !isLocal)
            return Error.Validation("callback.publicBaseUrl", "A URL pública precisa ser https; http só vale para o próprio computador.");

        return uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
    }

    /// <summary>O host (com porta, se não padrão) da URL pública: o que o <c>HostGuard</c> aceita só na rota de callback (RN-H36).</summary>
    public string? PublicHost => PublicBaseUrl is null ? null : new Uri(PublicBaseUrl).Authority;
}
