namespace ExtendFile.Noctua.Application.Common;

/// <summary>Nomes dos eventos enviados ao hub <c>/hubs/noctua</c>.</summary>
public static class RealtimeEvents
{
    public const string CardChanged = "CardChanged";
    public const string TodoItemChanged = "TodoItemChanged";
    public const string RunStateChanged = "RunStateChanged";
    public const string QueueStatusChanged = "QueueStatusChanged";
    public const string RunLogAppended = "RunLogAppended";
    public const string UsageLimitReached = "UsageLimitReached";
    public const string NotificationCreated = "NotificationCreated";
    public const string NotificationUpdated = "NotificationUpdated";
    public const string NotificationsRead = "NotificationsRead";

    /// <summary>Notificações excluídas pelo usuário (uma, ou todas) e o contador de não lidas depois disso (RN-N13).</summary>
    public const string NotificationsDeleted = "NotificationsDeleted";

    /// <summary>Uma consulta de uma etapa de polling terminou (RN-H24).</summary>
    public const string PollAttempt = "poll-attempt";

    /// <summary>A execução parou esperando o callback de uma etapa (RN-H32).</summary>
    public const string CallbackWaiting = "callback-waiting";

    /// <summary>O callback chegou (RN-H38); nunca leva o token.</summary>
    public const string CallbackReceived = "callback-received";

    public const string CallbackExpired = "callback-expired";
    public const string CallbackExtended = "callback-extended";
}
