using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Notification.Constants;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Domain.Modules.Notification.Services;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

public partial class Automation
{
    /// <summary>O que o usuário escolheu por tipo; o que não está aqui vale o padrão do catálogo. Não faz parte da definição versionada.</summary>
    public IReadOnlyDictionary<NotificationType, bool> NotificationPreferences { get; private set; } = new Dictionary<NotificationType, bool>();

    /// <summary>Até quando as notificações da automação ficam sem alerta (RN-N09); nulo com <see cref="NotificationsMutedIndefinitely"/> falso = não silenciada.</summary>
    public DateTime? NotificationsMutedUntilUtc { get; private set; }

    public bool NotificationsMutedIndefinitely { get; private set; }

    /// <summary>O tipo está ligado para esta automação? Os de prioridade alta e os resumos estão sempre (RN-N06).</summary>
    public bool IsNotificationEnabled(NotificationType type)
    {
        var info = NotificationCatalog.Get(type);
        if (!info.Configurable)
            return true;

        return NotificationPreferences.TryGetValue(type, out var chosen) ? chosen : info.DefaultEnabled;
    }

    /// <summary>
    /// Liga ou desliga tipos. Só tipos configuráveis (média e baixa): desligar um de prioridade alta é recusado, porque a única
    /// forma de calar esses é silenciar a automação (RN-N06). Nada muda se algum for recusado.
    /// </summary>
    public ErrorOr<Success> SetNotificationPreferences(IReadOnlyDictionary<NotificationType, bool> changes, DateTime nowUtc)
    {
        var errors = new List<Error>();
        foreach (var (type, enabled) in changes)
        {
            if (!Enum.IsDefined(type) || type >= NotificationType.QuietSummary)
                errors.Add(NotificationErrors.NotConfigurable(type));
            else if (!NotificationCatalog.Get(type).Configurable)
            {
                // Ligar o que já é sempre ligado não é erro; desligar, sim.
                if (!enabled)
                    errors.Add(NotificationErrors.CannotDisable(type));
            }
        }

        if (errors.Count > 0)
            return errors;

        var merged = new Dictionary<NotificationType, bool>(NotificationPreferences);
        foreach (var (type, enabled) in changes.Where(c => NotificationCatalog.Get(c.Key).Configurable))
            merged[type] = enabled;

        NotificationPreferences = merged;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>Silencia (ou volta a alertar) as notificações da automação. As notificações continuam registradas, sem alerta (RN-N09).</summary>
    public void MuteNotifications(NotificationMuteMode mode, DateTime nowUtc)
    {
        NotificationsMutedIndefinitely = mode == NotificationMuteMode.UntilReactivated;
        NotificationsMutedUntilUtc = mode switch
        {
            NotificationMuteMode.OneHour => nowUtc.AddHours(1),
            NotificationMuteMode.OneDay => nowUtc.AddDays(1),
            _ => null
        };
        UpdatedAtUtc = nowUtc;
    }

    public bool AreNotificationsMuted(DateTime nowUtc)
        => NotificationsMutedIndefinitely || (NotificationsMutedUntilUtc is { } until && nowUtc < until);
}
