using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

/// <param name="Message">Orientação ao usuário, em português.</param>
/// <param name="Detail">Texto original do Claude Code, quando houver (útil no log e no teste de modelo).</param>
/// <param name="ReleaseAtUtc">Quando o limite de uso é liberado (só em <see cref="ClaudeFailureKind.UsageLimit"/>).</param>
/// <param name="MaxRetries">Teto de novas tentativas quando a falha é incerta (<see cref="ClaudeFailureKind.Unknown"/>).</param>
public sealed record ClaudeFailure(
    ClaudeFailureKind Kind,
    string Message,
    string? Detail = null,
    DateTime? ReleaseAtUtc = null,
    int? MaxRetries = null)
{
    /// <summary>Limite de uso, rede, modelo sobrecarregado: esperar e tentar de novo pode resolver (RN-E06).</summary>
    public bool IsTemporary => Kind is
        ClaudeFailureKind.UsageLimit or ClaudeFailureKind.RateLimited or
        ClaudeFailureKind.Network or ClaudeFailureKind.ModelUnavailable or ClaudeFailureKind.Unknown;

    /// <summary>CLI ausente, não autenticado, modelo inexistente...: só o usuário resolve; não há nova tentativa (RN-E06).</summary>
    public bool IsConfiguration => Kind is
        ClaudeFailureKind.CliNotFound or ClaudeFailureKind.NotAuthenticated or
        ClaudeFailureKind.ModelNotFound or ClaudeFailureKind.InvalidArguments or
        ClaudeFailureKind.InsufficientCredit or ClaudeFailureKind.MaxTurnsReached;
}
