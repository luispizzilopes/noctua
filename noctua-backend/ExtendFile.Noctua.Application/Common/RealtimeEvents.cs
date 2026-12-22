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

    /// <summary>Uma consulta de uma etapa de polling terminou (RN-H24).</summary>
    public const string PollAttempt = "poll-attempt";
}
