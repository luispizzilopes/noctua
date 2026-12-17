using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using NotificationAggregate = ExtendFile.Noctua.Domain.Modules.Notification.Aggregates.Notification;

namespace ExtendFile.Noctua.Application.Modules.Notification.Responses;

/// <param name="LinkKind">Para onde o atalho leva: a execução, o log dela ou a automação.</param>
/// <param name="LinkTargetId">O id da execução ou da automação do atalho.</param>
/// <param name="Alert">A tela deve mostrar um aviso temporário (prioridade alta ou média, fora do silêncio) (RN-N10).</param>
/// <param name="Actions">O que dá para fazer na notificação; vazio depois de resolvida (RN-N04).</param>
public record NotificationResponse(
    Guid Id,
    NotificationType Type,
    NotificationPriority Priority,
    string Title,
    string Message,
    Guid? AutomationId,
    string? AutomationName,
    Guid? RunId,
    NotificationLinkKind LinkKind,
    Guid? LinkTargetId,
    int Count,
    DateTime FirstAtUtc,
    DateTime LastAtUtc,
    bool Alert,
    bool Read,
    DateTime? ReadAtUtc,
    bool Resolved,
    DateTime? ResolvedAtUtc,
    IReadOnlyList<NotificationAction> Actions)
{
    public static NotificationResponse From(NotificationAggregate n) => new(
        n.Id, n.Type, n.Priority, n.Title, n.Message, n.AutomationId, n.AutomationName, n.RunId, n.LinkKind,
        n.LinkKind switch
        {
            NotificationLinkKind.Run or NotificationLinkKind.RunLog => n.RunId,
            NotificationLinkKind.Automation => n.AutomationId,
            _ => null
        },
        n.Count, n.FirstAtUtc, n.LastAtUtc, n.Alert, n.IsRead, n.ReadAtUtc, n.IsResolved, n.ResolvedAtUtc, n.AvailableActions);
}

public record UnreadCountResponse(int Unread);
