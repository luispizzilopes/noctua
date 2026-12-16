using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>Quando a etapa seguinte começa (RN-S07): depois de um atraso <b>ou</b> a partir de um horário, nunca os dois.</summary>
/// <param name="StartAt">Horário "HH:mm" no fuso da automação; se já passou, a etapa começa imediatamente.</param>
public sealed record LinkTiming(int? DelayMinutes = null, string? StartAt = null)
{
    public bool IsEmpty => DelayMinutes is null && StartAt is null;

    public static ErrorOr<LinkTiming?> Create(int? delayMinutes, string? startAt, string path)
    {
        var start = string.IsNullOrWhiteSpace(startAt) ? null : startAt.Trim();
        if (delayMinutes is null && start is null)
            return (LinkTiming?)null;

        if (delayMinutes is not null && start is not null)
            return AutomationErrors.Invalid(path, "Informe um atraso ou um horário de início, não os dois.");
        if (delayMinutes is < 1 or > Defaults.MaxDelayMinutes)
            return AutomationErrors.Invalid($"{path}.delayMinutes", $"O atraso deve estar entre 1 minuto e {Defaults.MaxDelayMinutes} minutos.");
        if (start is not null && !ClockTime.IsValid(start))
            return AutomationErrors.Invalid($"{path}.startAt", "O horário de início deve estar no formato HH:mm.");

        return new LinkTiming(delayMinutes, start);
    }
}
