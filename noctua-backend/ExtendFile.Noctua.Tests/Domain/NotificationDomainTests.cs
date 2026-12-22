using ExtendFile.Noctua.Domain.Modules.Notification.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Domain.Modules.Notification.Services;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using NotificationAggregate = ExtendFile.Noctua.Domain.Modules.Notification.Aggregates.Notification;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Os 12 tipos (tabela de Notificações), o agregado, o agrupamento e as preferências por automação (RN-N02, RN-N06, RN-N07, RN-N09).</summary>
public class NotificationDomainTests
{
    private static readonly DateTime T = new(2026, 12, 16, 3, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AutomationId = Guid.NewGuid();

    private static NotificationDraft Draft(NotificationType type = NotificationType.ActionBlocked, string message = "bloqueou", Guid? automation = null, string? subject = null)
        => new(type, "Título", message, automation ?? AutomationId, "Pesquisa diária", Guid.NewGuid(), subject);

    // ---------- catálogo (RN-N02)

    [Theory]
    [InlineData(NotificationType.ApprovalPending, NotificationPriority.High, true)]
    [InlineData(NotificationType.RunFailed, NotificationPriority.High, true)]
    [InlineData(NotificationType.AutomationSuspended, NotificationPriority.High, true)]
    [InlineData(NotificationType.UsageLimitReached, NotificationPriority.High, true)]
    [InlineData(NotificationType.ActionBlocked, NotificationPriority.Medium, true)]
    [InlineData(NotificationType.ModelUnavailable, NotificationPriority.Medium, true)]
    [InlineData(NotificationType.MissedRuns, NotificationPriority.Medium, true)]
    [InlineData(NotificationType.PullRequestOpened, NotificationPriority.Medium, true)]
    [InlineData(NotificationType.ApprovalExpiring, NotificationPriority.Medium, true)]
    [InlineData(NotificationType.RunCompleted, NotificationPriority.Low, false)]
    [InlineData(NotificationType.RunCompletedWithoutAction, NotificationPriority.Low, false)]
    [InlineData(NotificationType.BudgetReached, NotificationPriority.Low, true)]
    public void Each_type_has_the_priority_and_default_of_the_table(NotificationType type, NotificationPriority priority, bool defaultEnabled)
    {
        var info = NotificationCatalog.Get(type);

        Assert.Equal((priority, defaultEnabled), (info.Priority, info.DefaultEnabled));
    }

    [Fact]
    public void There_are_thirteen_event_types_and_only_completed_and_completed_without_action_start_off()
    {
        Assert.Equal(13, NotificationCatalog.EventTypes.Count);
        Assert.Equal(
            [NotificationType.RunCompleted, NotificationType.RunCompletedWithoutAction],
            NotificationCatalog.EventTypes.Where(t => !t.DefaultEnabled).Select(t => t.Type).Order());
    }

    [Fact]
    public void High_priority_types_are_never_configurable_and_the_others_are()
    {
        Assert.All(NotificationCatalog.EventTypes.Where(t => t.Priority == NotificationPriority.High), t => Assert.False(t.Configurable));
        Assert.All(NotificationCatalog.EventTypes.Where(t => t.Priority != NotificationPriority.High), t => Assert.True(t.Configurable));
    }

    [Fact]
    public void Approvals_offer_approve_and_reject_failures_offer_rerun_and_suspensions_offer_reactivate()
    {
        Assert.Equal([NotificationAction.Approve, NotificationAction.Reject], NotificationCatalog.Get(NotificationType.ApprovalPending).Actions);
        Assert.Equal([NotificationAction.Approve, NotificationAction.Reject], NotificationCatalog.Get(NotificationType.ApprovalExpiring).Actions);
        Assert.Equal([NotificationAction.Rerun], NotificationCatalog.Get(NotificationType.RunFailed).Actions);
        Assert.Contains(NotificationAction.Reactivate, NotificationCatalog.Get(NotificationType.AutomationSuspended).Actions);
        Assert.Contains(NotificationAction.OpenSettings, NotificationCatalog.Get(NotificationType.AutomationSuspended).Actions);
        Assert.Contains(NotificationAction.GrantPermission, NotificationCatalog.Get(NotificationType.ActionBlocked).Actions);
        Assert.Contains(NotificationAction.RunNow, NotificationCatalog.Get(NotificationType.MissedRuns).Actions);
    }

    [Fact]
    public void Actionable_types_never_group_because_each_one_is_about_a_different_subject()
    {
        Assert.All(NotificationCatalog.All.Where(t => t.Actions.Any(a => a is NotificationAction.Approve or NotificationAction.Rerun or NotificationAction.Reactivate)),
            t => Assert.False(t.Groupable));
        Assert.True(NotificationCatalog.Get(NotificationType.ActionBlocked).Groupable);
    }

    // ---------- agregado (RN-N02)

    [Fact]
    public void A_notification_keeps_what_the_draft_said_plus_priority_link_and_dates()
    {
        var draft = Draft(NotificationType.ApprovalPending, "precisa de você", subject: "approval:x");

        var notification = NotificationAggregate.Create(draft, alert: true, T);

        Assert.Equal((NotificationType.ApprovalPending, NotificationPriority.High, "Título", "precisa de você"),
            (notification.Type, notification.Priority, notification.Title, notification.Message));
        Assert.Equal((draft.AutomationId, "Pesquisa diária", draft.RunId, NotificationLinkKind.Run, "approval:x"),
            (notification.AutomationId, notification.AutomationName, notification.RunId, notification.LinkKind, notification.SubjectRef));
        Assert.Equal((1, T, T, true, false, false), (notification.Count, notification.FirstAtUtc, notification.LastAtUtc, notification.Alert, notification.IsRead, notification.IsResolved));
        Assert.Equal([NotificationAction.Approve, NotificationAction.Reject], notification.AvailableActions);
    }

    [Fact]
    public void Long_texts_are_truncated_to_the_limits()
    {
        var notification = NotificationAggregate.Create(
            new NotificationDraft(NotificationType.RunFailed, new string('t', 500), new string('m', 5000), null, null, null), false, T);

        Assert.Equal(NotificationAggregate.TitleMaxLength, notification.Title.Length);
        Assert.Equal(NotificationAggregate.MessageMaxLength, notification.Message.Length);
    }

    [Fact]
    public void Resolving_hides_the_actions_and_also_reads_it()
    {
        var notification = NotificationAggregate.Create(Draft(NotificationType.ApprovalPending), true, T);

        notification.Resolve(T.AddMinutes(5));

        Assert.True(notification.IsResolved);
        Assert.True(notification.IsRead);
        Assert.Empty(notification.AvailableActions);
        Assert.Equal("Notification.AlreadyResolved", notification.EnsureCanAct(NotificationAction.Approve).FirstError.Code);
    }

    [Fact]
    public void Marking_read_twice_keeps_the_first_time()
    {
        var notification = NotificationAggregate.Create(Draft(), true, T);

        notification.MarkRead(T.AddMinutes(1));
        notification.MarkRead(T.AddMinutes(9));

        Assert.Equal(T.AddMinutes(1), notification.ReadAtUtc);
    }

    [Fact]
    public void Only_the_actions_of_the_type_can_be_taken()
    {
        var failed = NotificationAggregate.Create(Draft(NotificationType.RunFailed), true, T);

        Assert.False(failed.EnsureCanAct(NotificationAction.Rerun).IsError);
        Assert.Equal("Notification.ActionNotAvailable", failed.EnsureCanAct(NotificationAction.Approve).FirstError.Code);
    }

    // ---------- agrupamento (RN-N07)

    [Fact]
    public void Three_events_within_the_hour_become_one_notification_with_the_count_and_the_last_time()
    {
        var notification = NotificationAggregate.Create(Draft(), true, T);

        notification.AddOccurrence("segundo", T.AddMinutes(10));
        notification.AddOccurrence("terceiro", T.AddMinutes(20));

        Assert.Equal((3, T, T.AddMinutes(20), "terceiro"), (notification.Count, notification.FirstAtUtc, notification.LastAtUtc, notification.Message));
    }

    [Fact]
    public void The_window_counts_from_the_first_event_and_is_exclusive_at_one_hour()
    {
        var notification = NotificationAggregate.Create(Draft(), true, T);
        notification.AddOccurrence("depois", T.AddMinutes(50));

        Assert.True(notification.CanGroup(NotificationType.ActionBlocked, AutomationId, T.AddMinutes(59)));
        Assert.False(notification.CanGroup(NotificationType.ActionBlocked, AutomationId, T.AddMinutes(60)));   // 1 h depois do PRIMEIRO, não do último
    }

    [Fact]
    public void Other_type_other_automation_read_or_resolved_never_group()
    {
        var notification = NotificationAggregate.Create(Draft(), true, T);
        var later = T.AddMinutes(5);

        Assert.False(notification.CanGroup(NotificationType.ModelUnavailable, AutomationId, later));
        Assert.False(notification.CanGroup(NotificationType.ActionBlocked, Guid.NewGuid(), later));

        notification.MarkRead(T.AddMinutes(1));
        Assert.False(notification.CanGroup(NotificationType.ActionBlocked, AutomationId, later));
    }

    [Fact]
    public void Types_that_do_not_group_never_accept_more_events()
    {
        var failed = NotificationAggregate.Create(Draft(NotificationType.RunFailed), true, T);

        Assert.False(failed.CanGroup(NotificationType.RunFailed, AutomationId, T.AddMinutes(1)));
    }

    // ---------- preferências e silêncio por automação (RN-N06, RN-N09)

    private static ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation NewAutomation() => Create();

    [Fact]
    public void Without_a_choice_the_catalog_default_applies()
    {
        var automation = NewAutomation();

        Assert.True(automation.IsNotificationEnabled(NotificationType.RunFailed));
        Assert.True(automation.IsNotificationEnabled(NotificationType.PullRequestOpened));
        Assert.False(automation.IsNotificationEnabled(NotificationType.RunCompleted));
        Assert.False(automation.IsNotificationEnabled(NotificationType.RunCompletedWithoutAction));
    }

    [Fact]
    public void A_medium_or_low_type_can_be_turned_off_and_a_default_off_type_turned_on()
    {
        var automation = NewAutomation();

        var result = automation.SetNotificationPreferences(new Dictionary<NotificationType, bool>
        {
            [NotificationType.PullRequestOpened] = false, [NotificationType.RunCompleted] = true
        }, T);

        Assert.False(result.IsError);
        Assert.False(automation.IsNotificationEnabled(NotificationType.PullRequestOpened));
        Assert.True(automation.IsNotificationEnabled(NotificationType.RunCompleted));
        Assert.True(automation.IsNotificationEnabled(NotificationType.ActionBlocked));   // o que não foi tocado segue o padrão
    }

    [Theory]
    [InlineData(NotificationType.RunFailed)]
    [InlineData(NotificationType.ApprovalPending)]
    [InlineData(NotificationType.AutomationSuspended)]
    [InlineData(NotificationType.UsageLimitReached)]
    public void A_high_priority_type_cannot_be_turned_off_and_nothing_changes(NotificationType type)
    {
        var automation = NewAutomation();

        var result = automation.SetNotificationPreferences(new Dictionary<NotificationType, bool>
        {
            [NotificationType.PullRequestOpened] = false, [type] = false
        }, T);

        Assert.True(result.IsError);
        Assert.Contains("só é possível silenciar", result.FirstError.Description);
        Assert.True(automation.IsNotificationEnabled(NotificationType.PullRequestOpened));   // tudo ou nada
        Assert.True(automation.IsNotificationEnabled(type));
    }

    [Fact]
    public void Turning_a_high_priority_type_on_is_harmless_and_the_summaries_are_not_preferences()
    {
        var automation = NewAutomation();

        Assert.False(automation.SetNotificationPreferences(new Dictionary<NotificationType, bool> { [NotificationType.RunFailed] = true }, T).IsError);
        Assert.True(automation.SetNotificationPreferences(new Dictionary<NotificationType, bool> { [NotificationType.DailySummary] = false }, T).IsError);
        Assert.True(automation.SetNotificationPreferences(new Dictionary<NotificationType, bool> { [(NotificationType)99] = true }, T).IsError);
    }

    [Fact]
    public void Muting_for_an_hour_a_day_or_until_reactivated()
    {
        var automation = NewAutomation();
        Assert.False(automation.AreNotificationsMuted(T));

        automation.MuteNotifications(NotificationMuteMode.OneHour, T);
        Assert.True(automation.AreNotificationsMuted(T.AddMinutes(59)));
        Assert.False(automation.AreNotificationsMuted(T.AddMinutes(60)));

        automation.MuteNotifications(NotificationMuteMode.OneDay, T);
        Assert.True(automation.AreNotificationsMuted(T.AddHours(23)));
        Assert.False(automation.AreNotificationsMuted(T.AddHours(24)));

        automation.MuteNotifications(NotificationMuteMode.UntilReactivated, T);
        Assert.True(automation.AreNotificationsMuted(T.AddYears(5)));

        automation.MuteNotifications(NotificationMuteMode.Off, T);
        Assert.False(automation.AreNotificationsMuted(T));
    }

    [Fact]
    public void Preferences_and_mute_do_not_create_a_new_version_of_the_definition()
    {
        var automation = CreateActive();
        var version = automation.CurrentVersion;

        automation.SetNotificationPreferences(new Dictionary<NotificationType, bool> { [NotificationType.PullRequestOpened] = false }, T);
        automation.MuteNotifications(NotificationMuteMode.OneDay, T);

        Assert.Equal(version, automation.CurrentVersion);
    }
}
