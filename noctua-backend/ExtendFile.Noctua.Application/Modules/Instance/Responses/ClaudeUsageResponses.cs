namespace ExtendFile.Noctua.Application.Modules.Instance.Responses;

/// <param name="Utilization">De 0 a 1: o quanto da janela do plano já foi usado.</param>
/// <param name="ResetsAtUtc">Quando a janela reinicia.</param>
/// <param name="Expired">A janela já reiniciou desde a leitura: o uso volta a zero e o valor real só aparece na próxima chamada ao Claude.</param>
public record UsageWindowResponse(double Utilization, DateTime ResetsAtUtc, bool Expired);

/// <summary>
/// O uso do plano do Claude (sessão de 5 horas e semana), como o próprio Claude Code informou na última chamada. Sem chamada
/// recente o valor fica velho: <paramref name="CapturedAtUtc"/> diz de quando é. Vazio se nunca houve leitura.
/// </summary>
public record ClaudeUsageResponse(UsageWindowResponse? FiveHour, UsageWindowResponse? SevenDay, DateTime? CapturedAtUtc);

/// <summary>O nome e o e-mail que o git da máquina usa nos commits (<c>user.name</c> e <c>user.email</c>).</summary>
public record GitProfileResponse(string? Name, string? Email);
