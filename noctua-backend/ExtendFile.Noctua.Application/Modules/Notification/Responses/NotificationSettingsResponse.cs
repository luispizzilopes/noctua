using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Domain.Modules.Notification.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Notification.Responses;

public record NotificationPreferenceResponse(NotificationType Type, NotificationPriority Priority, bool Enabled, bool Configurable);

/// <summary>As preferências de notificação de uma automação e o silêncio dela (RN-N06, RN-N09).</summary>
public record NotificationSettingsResponse(
    Guid AutomationId, IReadOnlyList<NotificationPreferenceResponse> Preferences, bool Muted, DateTime? MutedUntilUtc, bool MutedIndefinitely)
{
    public static NotificationSettingsResponse From(AutomationAggregate automation, DateTime nowUtc) => new(
        automation.Id,
        NotificationCatalog.EventTypes.Select(t => new NotificationPreferenceResponse(
            t.Type, t.Priority, automation.IsNotificationEnabled(t.Type), t.Configurable)).ToList(),
        automation.AreNotificationsMuted(nowUtc), automation.NotificationsMutedUntilUtc, automation.NotificationsMutedIndefinitely);
}
