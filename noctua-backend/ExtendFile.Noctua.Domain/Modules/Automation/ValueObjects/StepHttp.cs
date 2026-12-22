using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>Um par nome/valor (header, query ou campo de formulário). O valor aceita marcadores e <c>{segredos.NOME}</c>.</summary>
public sealed record HttpPair(string Name, string Value);

/// <summary>O body: JSON e texto vão em <paramref name="Text"/>; formulário, em <paramref name="Form"/>.</summary>
public sealed record HttpBody(HttpBodyKind Kind, string? Text = null, IReadOnlyList<HttpPair>? Form = null);

/// <summary>
/// A requisição de uma etapa do tipo HTTP (RN-H02): faz parte da definição versionada (RN-A08) e vai serializada em uma coluna
/// da etapa. URL vazia é "ainda não preenchida": salva como rascunho, mas bloqueia a ativação (RN-A05).
/// </summary>
/// <param name="AcceptedStatuses">Vazio: qualquer 2xx (RN-H06).</param>
/// <param name="TimeoutSeconds">Padrão 30 s, no máximo 5 min (RN-H05).</param>
/// <param name="VerifyTls">Desligar é explícito, por etapa, e avisado (RN-H05).</param>
/// <param name="StoreBody">Guarda o corpo da resposta mascarado, com teto (RN-H09).</param>
/// <param name="RetryNonIdempotent">Permite repetir POST e PATCH, com <c>Idempotency-Key</c> (RN-H07).</param>
public sealed record StepHttp(
    HttpVerb Method,
    string Url,
    IReadOnlyList<HttpPair> Headers,
    IReadOnlyList<HttpPair> Query,
    HttpBody? Body = null,
    IReadOnlyList<int>? AcceptedStatuses = null,
    int TimeoutSeconds = StepHttp.DefaultTimeoutSeconds,
    bool VerifyTls = true,
    bool StoreBody = false,
    bool RetryNonIdempotent = false)
{
    public const int DefaultTimeoutSeconds = 30;
    public const int MaxTimeoutSeconds = 300;
    public const int MaxUrlLength = 2048;
    public const int MaxPairs = 50;
    public const int MaxBodyLength = 1_000_000;

    /// <summary>Campos que o retorno da etapa HTTP sempre traz (RN-H08), além de <c>resumo</c>.</summary>
    public static readonly IReadOnlyList<string> OutputFields = ["status", "cabecalhos", "corpo", "duracao_ms"];

    /// <summary>Os campos numéricos do retorno padrão entram no grafo para as condições da ligação (ex.: <c>status &gt;= 400</c>).</summary>
    public static IReadOnlyList<ReturnField> WithImplicitFields(ActionType type, IReadOnlyList<ReturnField> declared)
        => type switch
        {
            ActionType.Http => [new ReturnField("status", ReturnFieldType.Number), new ReturnField("duracao_ms", ReturnFieldType.Number), .. declared],
            ActionType.HttpPolling => [new ReturnField("status", ReturnFieldType.Number), new ReturnField("duracao_ms", ReturnFieldType.Number),
                new ReturnField("consultas", ReturnFieldType.Number), .. declared],
            _ => declared
        };

    /// <summary>Todos os textos da requisição em que marcadores e segredos valem (RN-H03, RN-H04): URL, query, headers e body.</summary>
    public IEnumerable<string> Texts()
    {
        yield return Url;
        foreach (var pair in Query.Concat(Headers))
        {
            yield return pair.Name;
            yield return pair.Value;
        }

        if (Body?.Text is { } text)
            yield return text;
        foreach (var pair in Body?.Form ?? [])
        {
            yield return pair.Name;
            yield return pair.Value;
        }
    }

    public bool IsUnsafeToRepeat => Method is HttpVerb.Post or HttpVerb.Patch;
}
