using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>O último estado conhecido dos limites do plano e quando foi lido.</summary>
public sealed record ClaudeUsageSnapshot(ClaudeUsageWindow? FiveHour, ClaudeUsageWindow? SevenDay, DateTime CapturedAtUtc);

/// <summary>
/// Guarda o último estado dos limites de uso (sessão de 5 horas e semana) que o Claude Code informou. O valor só muda
/// quando alguma chamada ao Claude acontece; por isso a leitura vem com a hora em que foi capturada.
/// </summary>
public interface IClaudeUsageStore
{
    ClaudeUsageSnapshot? Latest { get; }

    void Record(ClaudeRateLimit limit);
}
