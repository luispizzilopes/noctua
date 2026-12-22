using System.Globalization;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

public enum HttpFailureClass
{
    /// <summary>Vale repetir: timeout, rede, 5xx e 429.</summary>
    Temporary = 1,

    /// <summary>Repetir não resolve: outros 4xx, status fora do critério, resposta grande demais.</summary>
    Permanent = 2,

    /// <summary>O que foi configurado nunca vai funcionar: destino, certificado, redirects, marcador.</summary>
    Configuration = 3
}

/// <summary>Erro de transporte, antes de haver um status.</summary>
public enum HttpTransportError
{
    Timeout = 1,
    Network = 2,
    ResponseTooLarge = 3,
    TooManyRedirects = 4,
    CertificateInvalid = 5,
    DestinationBlocked = 6,
    InvalidRequest = 7
}

/// <param name="Wait">Espera mínima pedida pelo servidor (<c>Retry-After</c>), já limitada pelo teto.</param>
/// <param name="GiveUp">A espera pedida passa do teto: não repetir, em vez de dormir.</param>
public sealed record HttpFailure(HttpFailureClass Class, string Message, TimeSpan? Wait = null, bool GiveUp = false);

/// <summary>Mapeia status e erro de transporte para a classe da falha e a espera da nova tentativa (RN-H06, RN-H07). Puro.</summary>
public static class HttpFailureClassifier
{
    /// <summary>Acima disto, o servidor pedindo espera vira falha em vez de a execução dormir.</summary>
    public static readonly TimeSpan RetryAfterCeiling = TimeSpan.FromMinutes(10);

    /// <summary>Nulo quando o status atende o critério de sucesso (<paramref name="accepted"/> vazio = qualquer 2xx).</summary>
    public static HttpFailure? ClassifyStatus(int status, IReadOnlyCollection<int>? accepted, string? retryAfter, DateTime nowUtc)
    {
        var success = accepted is { Count: > 0 } ? accepted.Contains(status) : status is >= 200 and < 300;
        if (success)
            return null;

        if (status is 429 or >= 500)
        {
            var wait = ParseRetryAfter(retryAfter, nowUtc);
            var giveUp = wait > RetryAfterCeiling;
            return new HttpFailure(
                HttpFailureClass.Temporary, $"O servidor respondeu {status}.",
                giveUp ? null : wait, giveUp);
        }

        return new HttpFailure(HttpFailureClass.Permanent, $"O servidor respondeu {status}, fora do critério de sucesso da etapa.");
    }

    public static HttpFailure ClassifyError(HttpTransportError error, string? detail = null) => error switch
    {
        HttpTransportError.Timeout => new(HttpFailureClass.Temporary, detail ?? "A requisição passou do tempo limite."),
        HttpTransportError.Network => new(HttpFailureClass.Temporary, detail ?? "Falha de rede ao enviar a requisição."),
        HttpTransportError.ResponseTooLarge => new(HttpFailureClass.Permanent, detail ?? "Resposta grande demais."),
        HttpTransportError.TooManyRedirects => new(HttpFailureClass.Configuration, detail ?? "Redirects demais."),
        HttpTransportError.CertificateInvalid => new(HttpFailureClass.Configuration, detail ?? "O certificado do servidor não é válido."),
        HttpTransportError.DestinationBlocked => new(HttpFailureClass.Configuration, detail ?? "O destino não é permitido."),
        _ => new(HttpFailureClass.Configuration, detail ?? "A requisição é inválida.")
    };

    /// <summary><c>Retry-After</c>: segundos ou data HTTP. Ausente ou ilegível = nulo.</summary>
    public static TimeSpan? ParseRetryAfter(string? value, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim();
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
            return TimeSpan.FromSeconds(seconds);

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
        {
            var wait = date.UtcDateTime - nowUtc;
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        return null;
    }
}
