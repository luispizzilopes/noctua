using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Notification.Constants;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Domain.Modules.Notification.Services;

namespace ExtendFile.Noctua.Domain.Modules.Notification.Aggregates;

/// <summary>
/// O que o tratador de um evento quer avisar (RN-N02). O <c>NotificationPublisher</c> decide o que fazer com isso: preferência,
/// agrupamento, silêncio e alerta.
/// </summary>
/// <param name="SubjectRef">O assunto de que a notificação trata (ex.: <c>approval:&lt;run&gt;</c>); quem o resolver por outro caminho resolve a notificação (RN-N04).</param>
public sealed record NotificationDraft(
    NotificationType Type, string Title, string Message, Guid? AutomationId, string? AutomationName, Guid? RunId, string? SubjectRef = null);

/// <summary>
/// Notificação local (RN-N01 a RN-N12). Acionável enquanto não for resolvida; eventos iguais da mesma automação em até 1 h se
/// juntam nela, com contador e a data do último evento (RN-N07).
/// </summary>
public class Notification : AggregateRoot<Guid>
{
    public const int TitleMaxLength = 200;
    public const int MessageMaxLength = 2000;

    /// <summary>Janela de agrupamento: eventos iguais até 1 h depois do primeiro da notificação ainda não lida (RN-N07).</summary>
    public static readonly TimeSpan GroupingWindow = TimeSpan.FromHours(1);

    public NotificationType Type { get; private set; }
    public NotificationPriority Priority { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public Guid? AutomationId { get; private set; }
    public string? AutomationName { get; private set; }
    public Guid? RunId { get; private set; }
    public NotificationLinkKind LinkKind { get; private set; }
    public string? SubjectRef { get; private set; }

    /// <summary>Tipo + automação: eventos com a mesma chave podem se agrupar.</summary>
    public string GroupKey { get; private set; } = string.Empty;

    public int Count { get; private set; } = 1;
    public DateTime FirstAtUtc { get; private set; }
    public DateTime LastAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>A tela deve avisar com um alerta temporário? Falso em horário de silêncio e com a automação silenciada (RN-N08 a RN-N10).</summary>
    public bool Alert { get; private set; }

    public DateTime? ReadAtUtc { get; private set; }

    /// <summary>A pendência que ela trata foi resolvida (pela própria notificação ou por outro caminho); some o que dava para fazer (RN-N04).</summary>
    public DateTime? ResolvedAtUtc { get; private set; }

    private Notification() { }

    public static string GroupKeyOf(NotificationType type, Guid? automationId) => $"{type}:{automationId:N}";

    public bool IsRead => ReadAtUtc is not null;
    public bool IsResolved => ResolvedAtUtc is not null;

    /// <summary>As ações que ainda dá para fazer: as do tipo, até a notificação ser resolvida.</summary>
    public IReadOnlyList<NotificationAction> AvailableActions
        => IsResolved ? [] : NotificationCatalog.Get(Type).Actions;

    public static Notification Create(NotificationDraft draft, bool alert, DateTime nowUtc)
    {
        var info = NotificationCatalog.Get(draft.Type);
        return new Notification
        {
            Id = Guid.NewGuid(),
            Type = draft.Type,
            Priority = info.Priority,
            Title = Truncate(draft.Title, TitleMaxLength),
            Message = Truncate(draft.Message, MessageMaxLength),
            AutomationId = draft.AutomationId,
            AutomationName = draft.AutomationName,
            RunId = draft.RunId,
            LinkKind = info.Link,
            SubjectRef = draft.SubjectRef,
            GroupKey = GroupKeyOf(draft.Type, draft.AutomationId),
            FirstAtUtc = nowUtc,
            LastAtUtc = nowUtc,
            CreatedAtUtc = nowUtc,
            Alert = alert
        };
    }

    /// <summary>Esta notificação ainda pode receber mais um evento do mesmo grupo? (não lida, aberta e dentro da janela de 1 h)</summary>
    public bool CanGroup(NotificationType type, Guid? automationId, DateTime nowUtc)
        => NotificationCatalog.Get(Type).Groupable
           && GroupKey == GroupKeyOf(type, automationId)
           && !IsRead && !IsResolved
           && nowUtc - FirstAtUtc < GroupingWindow;

    /// <summary>Mais um evento igual: soma ao contador, guarda o horário do último e traz a mensagem dele (RN-N07).</summary>
    public void AddOccurrence(string message, DateTime nowUtc)
    {
        Count++;
        LastAtUtc = nowUtc;
        Message = Truncate(message, MessageMaxLength);
    }

    public void MarkRead(DateTime nowUtc) => ReadAtUtc ??= nowUtc;

    public void Resolve(DateTime nowUtc)
    {
        ResolvedAtUtc ??= nowUtc;
        ReadAtUtc ??= nowUtc;
    }

    /// <summary>A ação existe no tipo e a notificação ainda não foi resolvida (RN-N04).</summary>
    public ErrorOr<Success> EnsureCanAct(NotificationAction action)
    {
        if (IsResolved)
            return NotificationErrors.AlreadyResolved;

        return NotificationCatalog.Get(Type).Actions.Contains(action) ? Result.Success : NotificationErrors.ActionNotAvailable;
    }

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
