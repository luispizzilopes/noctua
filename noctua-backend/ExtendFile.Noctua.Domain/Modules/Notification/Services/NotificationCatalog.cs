using ExtendFile.Noctua.Domain.Modules.Notification.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Notification.Services;

/// <param name="DefaultEnabled">Ligada ou desligada quando a automação não escolheu (concluída e concluída sem ação vêm desligadas).</param>
/// <param name="Configurable">Pode ser desligada por automação. Prioridade alta nunca pode: só silenciada (RN-N06).</param>
/// <param name="Groupable">Eventos iguais da mesma automação se juntam numa só notificação (RN-N07). As acionáveis não: cada uma trata de um assunto.</param>
public sealed record NotificationTypeInfo(
    NotificationType Type,
    NotificationPriority Priority,
    bool DefaultEnabled,
    bool Configurable,
    bool Groupable,
    IReadOnlyList<NotificationAction> Actions,
    NotificationLinkKind Link);

/// <summary>A tabela de tipos num lugar só, para não espalhar prioridade, padrão e ações pelos tratadores de eventos.</summary>
public static class NotificationCatalog
{
    private static readonly IReadOnlyDictionary<NotificationType, NotificationTypeInfo> Types = new[]
    {
        new NotificationTypeInfo(NotificationType.ApprovalPending, NotificationPriority.High, true, false, false,
            [NotificationAction.Approve, NotificationAction.Reject], NotificationLinkKind.Run),
        new NotificationTypeInfo(NotificationType.RunFailed, NotificationPriority.High, true, false, false,
            [NotificationAction.Rerun], NotificationLinkKind.RunLog),
        new NotificationTypeInfo(NotificationType.AutomationSuspended, NotificationPriority.High, true, false, false,
            [NotificationAction.Reactivate, NotificationAction.OpenSettings], NotificationLinkKind.Automation),
        new NotificationTypeInfo(NotificationType.UsageLimitReached, NotificationPriority.High, true, false, true,
            [], NotificationLinkKind.Run),

        new NotificationTypeInfo(NotificationType.ActionBlocked, NotificationPriority.Medium, true, true, true,
            [NotificationAction.GrantPermission], NotificationLinkKind.Run),
        new NotificationTypeInfo(NotificationType.ModelUnavailable, NotificationPriority.Medium, true, true, true,
            [], NotificationLinkKind.Run),
        new NotificationTypeInfo(NotificationType.MissedRuns, NotificationPriority.Medium, true, true, true,
            [NotificationAction.RunNow], NotificationLinkKind.Automation),
        new NotificationTypeInfo(NotificationType.PullRequestOpened, NotificationPriority.Medium, true, true, false,
            [], NotificationLinkKind.Run),
        new NotificationTypeInfo(NotificationType.ApprovalExpiring, NotificationPriority.Medium, true, true, false,
            [NotificationAction.Approve, NotificationAction.Reject], NotificationLinkKind.Run),

        new NotificationTypeInfo(NotificationType.CallbackExpiring, NotificationPriority.Medium, true, true, false,
            [NotificationAction.ExtendCallback], NotificationLinkKind.Run),

        new NotificationTypeInfo(NotificationType.RunCompleted, NotificationPriority.Low, false, true, true,
            [], NotificationLinkKind.Run),
        new NotificationTypeInfo(NotificationType.RunCompletedWithoutAction, NotificationPriority.Low, false, true, true,
            [], NotificationLinkKind.Run),
        new NotificationTypeInfo(NotificationType.BudgetReached, NotificationPriority.Low, true, true, true,
            [NotificationAction.OpenSettings], NotificationLinkKind.Automation),

        // Os resumos têm opção própria nas configurações da instância (silêncio e resumo diário), não preferência por automação.
        new NotificationTypeInfo(NotificationType.QuietSummary, NotificationPriority.Low, true, false, false, [], NotificationLinkKind.None),
        new NotificationTypeInfo(NotificationType.DailySummary, NotificationPriority.Low, true, false, false, [], NotificationLinkKind.None)
    }.ToDictionary(t => t.Type);

    public static IReadOnlyCollection<NotificationTypeInfo> All => Types.Values.ToList();

    /// <summary>Os 12 tipos que a automação pode configurar ou que geram aviso por evento (sem os dois resumos).</summary>
    public static IReadOnlyCollection<NotificationTypeInfo> EventTypes => Types.Values.Where(t => t.Type < NotificationType.QuietSummary).ToList();

    public static NotificationTypeInfo Get(NotificationType type) => Types[type];
}
