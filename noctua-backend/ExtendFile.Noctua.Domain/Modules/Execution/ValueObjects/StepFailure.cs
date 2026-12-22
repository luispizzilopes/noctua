using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

/// <param name="RetryAfterUtc">Limite de uso: quando o uso é liberado (pausa a fila toda, RN-L04).</param>
/// <param name="RetryLimit">Teto de novas tentativas para esta falha (falha não reconhecida: uma só); nulo = o da etapa.</param>
public sealed record StepFailure(FailureKind Kind, string Message, DateTime? RetryAfterUtc = null, int? RetryLimit = null)
{
    /// <remarks>Fora do limite de uso, <see cref="RetryAfterUtc"/> é a espera mínima pedida pelo servidor (ex.: <c>Retry-After</c>).</remarks>
    public bool CanRetry => Kind is FailureKind.Temporary or FailureKind.UsageLimit or FailureKind.Interrupted;

    public static StepFailure Interrupted { get; } = new(FailureKind.Interrupted, "Interrompida: o Noctua foi reiniciado durante a etapa.");
}
