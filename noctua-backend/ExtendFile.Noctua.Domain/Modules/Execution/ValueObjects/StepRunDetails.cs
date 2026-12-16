namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

/// <summary>Uma ação que o Claude tentou e a permissão da etapa negou (RN-P05).</summary>
public sealed record BlockedAction(string Tool, string? Target);

/// <summary>Consumo da etapa, somando todas as chamadas ao Claude Code (RN-M06). Custo só com chave de API.</summary>
public sealed record StepUsage(long DurationMs, long InputTokens, long OutputTokens, long CacheReadTokens, long CacheCreationTokens, decimal? CostUsd);

/// <summary>O que a etapa produziu fora do texto: arquivos, links, branch e PR (RN-S12).</summary>
public sealed record StepArtifacts(
    IReadOnlyList<string> Files, IReadOnlyList<string> Links, string? Branch = null, string? PullRequestUrl = null)
{
    public static StepArtifacts Empty { get; } = new([], []);
}

/// <summary>
/// Como a etapa foi executada: modelo efetivo, troca para o reserva, consumo, ações bloqueadas, artefatos e a sessão do
/// Claude Code. Fica junto da passagem pela etapa (<c>StepRun</c>).
/// </summary>
public sealed record StepRunDetails(
    string? EffectiveModel = null,
    string? SwitchedFromModel = null,
    bool Unrestricted = false,
    StepUsage? Usage = null,
    IReadOnlyList<BlockedAction>? BlockedActions = null,
    StepArtifacts? Artifacts = null,
    string? SessionId = null,
    string? Warning = null);
