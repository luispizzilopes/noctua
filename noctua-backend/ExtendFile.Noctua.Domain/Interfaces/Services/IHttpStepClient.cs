using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// A requisição pronta para sair: marcadores e segredos já resolvidos, mais a versão "para exibição" já mascarada, que é a
/// única que pode ir para log, histórico e prévia (RN-H04, RN-H12). Imutável; reaproveitada pelas etapas de polling e callback.
/// </summary>
/// <param name="Body">O texto do body, já codificado (formulário em <c>a=b&amp;c=d</c>); nulo sem body.</param>
/// <param name="ContentType">O do body: o header do usuário, se houver, senão o do formato escolhido.</param>
/// <param name="Headers">Sem o <c>Content-Type</c>, que vai com o body.</param>
public sealed record HttpRequestMessageSpec(
    HttpVerb Method,
    string Url,
    IReadOnlyList<HttpPair> Headers,
    string? Body,
    string? ContentType,
    TimeSpan Timeout,
    bool VerifyTls,
    string DisplayUrl,
    IReadOnlyList<HttpPair> DisplayHeaders,
    string? DisplayBody)
{
    public string Host => new Uri(Url).Host;
}

/// <param name="Headers">Um valor por nome (vários valores juntos por vírgula). Não mascarados: quem grava mascara.</param>
/// <param name="Body">Texto decodificado; a leitura é limitada (<see cref="IHttpStepClient.MaxResponseBytes"/>).</param>
public sealed record HttpResponseSnapshot(
    int Status, IReadOnlyList<HttpPair> Headers, string Body, string? ContentType, long DurationMs)
{
    public string? Header(string name)
        => Headers.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;
}

public sealed record HttpTransportFailure(HttpTransportError Error, string Message);

/// <summary>Ou a resposta, ou o erro de transporte classificado. Status 4xx/5xx é resposta, não erro.</summary>
public sealed record HttpSendResult(HttpResponseSnapshot? Response, HttpTransportFailure? Failure)
{
    public static HttpSendResult Ok(HttpResponseSnapshot response) => new(response, null);
    public static HttpSendResult Fail(HttpTransportError error, string message) => new(null, new HttpTransportFailure(error, message));
}

/// <summary>
/// Envia uma requisição já montada e devolve o que voltou. Não conhece etapa nem execução. A implementação confere o destino
/// (<c>IDestinationGuard</c>) a cada conexão, segue até 5 redirects e lê no máximo 5 MB (RN-H05, RN-H10). Cancelar o token
/// aborta a requisição com <see cref="OperationCanceledException"/>; estourar o timeout vira <see cref="HttpTransportError.Timeout"/>.
/// </summary>
public interface IHttpStepClient
{
    public const int MaxResponseBytes = 5 * 1024 * 1024;
    public const int MaxRedirects = 5;

    Task<HttpSendResult> SendAsync(HttpRequestMessageSpec request, CancellationToken cancellationToken);
}
