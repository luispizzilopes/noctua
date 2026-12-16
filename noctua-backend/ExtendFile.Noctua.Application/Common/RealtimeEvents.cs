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
}
