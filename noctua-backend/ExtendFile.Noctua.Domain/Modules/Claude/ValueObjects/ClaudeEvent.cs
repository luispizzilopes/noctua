namespace ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

/// <summary>Um acontecimento da execução do Claude Code, na ordem em que chega do stream.</summary>
public abstract record ClaudeEvent;

/// <summary>O processo subiu. <paramref name="Unrestricted"/> marca a execução com o selo de alerta (RN-P04).</summary>
public sealed record ClaudeStarted(bool Unrestricted) : ClaudeEvent;

public sealed record ClaudeToolUse(string ToolUseId, string ToolName, string? Target, string InputJson) : ClaudeEvent;

/// <summary>Ferramenta negada por falta de permissão: vira "ação bloqueada" no resultado (RN-P05).</summary>
public sealed record ClaudeToolDenied(string ToolName, string? Target, string? ToolUseId) : ClaudeEvent;

public sealed record ClaudeText(string Text) : ClaudeEvent;

/// <summary>Uma janela de limite de uso do plano: <c>five_hour</c> (sessão) ou <c>seven_day</c> (semanal).</summary>
/// <param name="Utilization">De 0 a 1: o quanto da janela já foi usado.</param>
public sealed record ClaudeUsageWindow(string Kind, double Utilization, DateTime ResetsAtUtc);

/// <summary>O estado dos limites do plano, informado pelo próprio Claude Code durante a execução (sem tocar em credenciais).</summary>
public sealed record ClaudeRateLimit(IReadOnlyList<ClaudeUsageWindow> Windows, string? Status, bool IsUsingOverage) : ClaudeEvent;

/// <summary>Consumo da execução inteira, informado no resultado final (RN-M06).</summary>
public sealed record ClaudeUsage(
    string? Model,
    long DurationMs,
    long InputTokens,
    long OutputTokens,
    long CacheReadTokens,
    long CacheCreationTokens,
    decimal? CostUsd,
    int? Turns) : ClaudeEvent;

/// <param name="SessionId">Permite retomar a conversa (<c>--resume</c>), por exemplo para corrigir o formato do retorno.</param>
public sealed record ClaudeResult(string Text, bool IsError, string? SessionId) : ClaudeEvent;

/// <summary>Último evento de uma execução que falhou.</summary>
public sealed record ClaudeError(ClaudeFailure Failure) : ClaudeEvent;

/// <summary>Linha que o Noctua não interpreta (hooks, tipos novos, texto solto): guardada para o log, sem interromper a etapa.</summary>
public sealed record ClaudeRaw(string Line, string? Type, string? Subtype) : ClaudeEvent;
