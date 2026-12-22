using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// Validação do remetente do callback (RN-H35): o <paramref name="Header"/> traz o segredo compartilhado ou a assinatura do corpo,
/// e o <paramref name="SecretName"/> é o NOME do segredo no cofre (nunca o valor, RN-P10).
/// </summary>
public sealed record CallbackSender(CallbackSenderKind Kind, string Header, string SecretName);

/// <summary>
/// A definição de uma etapa do tipo HTTP com callback (RN-H29 a RN-H44): a requisição inicial, o prazo da espera e a ação ao vencer,
/// as prorrogações permitidas, a condição de falha e a validação do remetente. Faz parte da definição versionada e vai serializada
/// numa coluna da etapa. O token e o hash nunca fazem parte da definição.
/// </summary>
/// <param name="Request">A requisição inicial; aceita <c>{callback.url}</c> e <c>{callback.token}</c> (RN-H30).</param>
/// <param name="Failure">Condições de falha sobre o corpo, os cabeçalhos e a query recebidos; uma verdadeira já falha a etapa (RN-H34).</param>
/// <param name="StoreBody">Guarda o corpo recebido inteiro, mascarado e com teto, sujeito à retenção do log (RN-H42).</param>
public sealed record StepCallback(
    StepHttp Request,
    int DeadlineMinutes = StepCallback.DefaultDeadlineMinutes,
    CallbackOnExpire OnExpire = CallbackOnExpire.Expire,
    int MaxExtensions = StepCallback.DefaultMaxExtensions,
    IReadOnlyList<Condition>? Failure = null,
    CallbackSender? Sender = null,
    bool StoreBody = false)
{
    public const int DefaultDeadlineMinutes = 24 * 60;
    public const int MaxDeadlineMinutes = 30 * 24 * 60;
    public const int DefaultMaxExtensions = 3;
    public const int MaxExtensionsLimit = 10;

    /// <summary>A prorrogação vai de 1 minuto a 30 dias por vez (RN-H32).</summary>
    public static readonly TimeSpan MinExtension = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaxExtension = TimeSpan.FromDays(30);

    /// <summary>O aviso de que a espera vai vencer sai 1 hora antes do prazo (RN-H43).</summary>
    public static readonly TimeSpan WarnBefore = TimeSpan.FromHours(1);

    /// <summary>Campos que o retorno da etapa de callback sempre traz (RN-H33), além de <c>resumo</c>.</summary>
    public static readonly IReadOnlyList<string> OutputFields = ["corpo", "cabecalhos", "query", "recebido_em", "sem_resposta"];

    /// <summary>Prefixos aceitos nos campos da condição de falha (RN-H34).</summary>
    public static readonly IReadOnlyList<string> ConditionRoots = ["corpo", "cabecalhos", "query"];

    public TimeSpan Deadline => TimeSpan.FromMinutes(DeadlineMinutes);
    public IReadOnlyList<Condition> FailureConditions => Failure ?? [];

    /// <summary>Todos os textos em que marcadores e segredos valem, mais a referência ao segredo do remetente, para as mesmas conferências do cofre.</summary>
    public IEnumerable<string> Texts()
        => Request.Texts().Concat(Sender is { SecretName.Length: > 0 } sender ? ["{segredos." + sender.SecretName + "}"] : []);

    /// <summary>A requisição inicial usa algum marcador do callback (RN-H30)?</summary>
    public bool UsesCallbackMarker => Request.Texts().Any(t => t.Contains("{callback.url}", StringComparison.Ordinal) || t.Contains("{callback.token}", StringComparison.Ordinal));
}
