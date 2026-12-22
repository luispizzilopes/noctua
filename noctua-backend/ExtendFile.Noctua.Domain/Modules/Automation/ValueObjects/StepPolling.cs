using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// A definição de uma etapa do tipo HTTP com polling (RN-H16 a RN-H22): requisição inicial opcional, requisição de consulta,
/// condições de término e limites. Faz parte da definição versionada e vai serializada numa coluna da etapa.
/// Condições de sucesso valem todas juntas (e); uma condição de falha verdadeira já basta (ou). Os campos usam o status
/// (<c>status</c>), cabeçalhos (<c>cabecalhos.nome</c>) e corpo JSON (<c>corpo.campo</c>) da resposta da consulta.
/// </summary>
public sealed record StepPolling(
    StepHttp? Initial,
    StepHttp Poll,
    IReadOnlyList<Condition> Success,
    IReadOnlyList<Condition> Failure,
    int IntervalSeconds = StepPolling.DefaultIntervalSeconds,
    PollBackoff Backoff = PollBackoff.Fixed,
    int DeadlineMinutes = StepPolling.DefaultDeadlineMinutes,
    int MaxAttempts = StepPolling.DefaultMaxAttempts,
    int MaxConsecutiveFailures = StepPolling.DefaultMaxConsecutiveFailures,
    PollOnExpire OnExpire = PollOnExpire.Expire)
{
    public const int DefaultIntervalSeconds = 30;
    public const int MinIntervalSeconds = 5;
    public const int MaxIntervalSeconds = 3600;
    public const int DefaultDeadlineMinutes = 60;
    public const int MaxDeadlineMinutes = 7 * 24 * 60;
    public const int DefaultMaxAttempts = 200;
    public const int MaxMaxAttempts = 1000;
    public const int DefaultMaxConsecutiveFailures = 5;
    public const int MaxMaxConsecutiveFailures = 50;
    public const int BackoffFactor = 2;
    public static readonly TimeSpan BackoffCeiling = TimeSpan.FromMinutes(10);
    public const int InitialResponseMaxBytes = 64 * 1024;

    /// <summary>Campos que o retorno da etapa de polling traz (RN-H28), além de <c>resumo</c>.</summary>
    public static readonly IReadOnlyList<string> OutputFields = ["status", "cabecalhos", "corpo", "duracao_ms", "consultas", "sem_resposta"];

    /// <summary>Prefixos aceitos nos campos das condições (RN-H19).</summary>
    public static readonly IReadOnlyList<string> ConditionRoots = ["status", "cabecalhos", "corpo"];

    public TimeSpan Interval => TimeSpan.FromSeconds(IntervalSeconds);
    public TimeSpan Deadline => TimeSpan.FromMinutes(DeadlineMinutes);

    /// <summary>Todos os textos em que marcadores e segredos valem, das duas requisições.</summary>
    public IEnumerable<string> Texts() => (Initial?.Texts() ?? []).Concat(Poll.Texts());
}
