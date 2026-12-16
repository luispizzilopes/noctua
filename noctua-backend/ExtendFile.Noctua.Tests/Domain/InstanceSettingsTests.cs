using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;
using ExtendFile.Noctua.Domain.Modules.Settings.Enums;
using ExtendFile.Noctua.Domain.Modules.Settings.Events;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Domain;

public class InstanceSettingsTests
{
    private static ErrorOr<Limits> NewLimits(
        int minInterval = 5, int maxConcurrent = 2, int maxRetries = 3, int failures = 5,
        int maxItems = 5, int maxRedo = 3, int deadlineHours = 24)
        => Limits.Create(minInterval, maxConcurrent, maxRetries, failures, maxItems, maxRedo, deadlineHours);

    [Fact]
    public void New_instance_has_the_default_values_from_the_rules()
    {
        var snapshot = InstanceSettings.CreateDefault().ToSnapshot();

        Assert.Equal("UTC", snapshot.TimeZoneId);
        Assert.Equal(5, snapshot.Limits.MinIntervalMinutes);        // RN-G03
        Assert.Equal(2, snapshot.Limits.MaxConcurrentRuns);         // RN-L01
        Assert.Equal(3, snapshot.Limits.MaxRetries);                // RN-E06
        Assert.Equal(5, snapshot.Limits.FailuresToSuspend);         // RN-E07
        Assert.Equal(5, snapshot.Limits.MaxItemsPerRepeat);         // RN-S18
        Assert.Equal(3, snapshot.Limits.MaxRedoCount);              // RN-S25
        Assert.Equal(24, snapshot.Limits.ApprovalDeadlineHours);    // RN-S09
        Assert.Equal(90, snapshot.Retention.LogDays);               // RN-E11
        Assert.Equal(30, snapshot.Retention.NotificationDays);      // RN-N05
        Assert.False(snapshot.QuietHours.Enabled);
        Assert.False(snapshot.DailyDigest.Enabled);
    }

    [Fact]
    public void Default_values_are_accepted_by_their_own_validation()
    {
        Assert.False(NewLimits().IsError);
        Assert.False(Retention.Create(90, 30).IsError);
    }

    [Theory]
    [InlineData(0, 2, 3, 5, 5, 3, 24, "Settings.Limits.MinIntervalMinutes")]
    [InlineData(5, 0, 3, 5, 5, 3, 24, "Settings.Limits.MaxConcurrentRuns")]
    [InlineData(5, 11, 3, 5, 5, 3, 24, "Settings.Limits.MaxConcurrentRuns")]
    [InlineData(5, 2, -1, 5, 5, 3, 24, "Settings.Limits.MaxRetries")]
    [InlineData(5, 2, 11, 5, 5, 3, 24, "Settings.Limits.MaxRetries")]
    [InlineData(5, 2, 3, 0, 5, 3, 24, "Settings.Limits.FailuresToSuspend")]
    [InlineData(5, 2, 3, 5, 0, 3, 24, "Settings.Limits.MaxItemsPerRepeat")]
    [InlineData(5, 2, 3, 5, 101, 3, 24, "Settings.Limits.MaxItemsPerRepeat")]
    [InlineData(5, 2, 3, 5, 5, -1, 24, "Settings.Limits.MaxRedoCount")]
    [InlineData(5, 2, 3, 5, 5, 11, 24, "Settings.Limits.MaxRedoCount")]
    [InlineData(5, 2, 3, 5, 5, 3, 0, "Settings.Limits.ApprovalDeadlineHours")]
    [InlineData(5, 2, 3, 5, 5, 3, 721, "Settings.Limits.ApprovalDeadlineHours")]
    public void Limits_outside_the_allowed_range_are_rejected(
        int minInterval, int maxConcurrent, int maxRetries, int failures, int maxItems, int maxRedo, int deadline, string expectedCode)
    {
        var result = NewLimits(minInterval, maxConcurrent, maxRetries, failures, maxItems, maxRedo, deadline);

        var error = Assert.Single(result.Errors);
        Assert.Equal(expectedCode, error.Code);
        Assert.Equal(ErrorType.Validation, error.Type);
    }

    [Theory]
    [InlineData(1, 1, 1, 0, 1, 0, 1)]
    [InlineData(1440, 10, 10, 50, 100, 10, 720)]
    public void Limits_at_the_boundaries_are_accepted(
        int minInterval, int maxConcurrent, int maxRetries, int failures, int maxItems, int maxRedo, int deadline)
    {
        if (failures == 0) failures = 1; // FailuresToSuspend começa em 1
        Assert.False(NewLimits(minInterval, maxConcurrent, maxRetries, failures, maxItems, maxRedo, deadline).IsError);
    }

    [Fact]
    public void Concurrency_error_message_states_the_allowed_range_in_portuguese()
    {
        var error = Assert.Single(NewLimits(maxConcurrent: 50).Errors);

        Assert.Equal("O número de execuções simultâneas deve estar entre 1 e 10.", error.Description);
    }

    [Fact]
    public void Several_invalid_limits_are_all_reported_together()
    {
        var result = NewLimits(minInterval: 0, maxConcurrent: 50, maxRetries: 99);

        Assert.Equal(3, result.Errors.Count);
    }

    [Theory]
    [InlineData(0, 30, "Settings.Retention.LogDays")]
    [InlineData(90, 0, "Settings.Retention.NotificationDays")]
    public void Retention_below_one_day_is_rejected(int logDays, int notificationDays, string expectedCode)
    {
        var error = Assert.Single(Retention.Create(logDays, notificationDays).Errors);

        Assert.Equal(expectedCode, error.Code);
    }

    [Fact]
    public void Quiet_hours_crossing_midnight_contain_the_early_morning()
    {
        var quiet = QuietHours.Create(true, new TimeOnly(23, 0), new TimeOnly(7, 0)).Value;

        Assert.True(quiet.Contains(new TimeOnly(2, 0)));
        Assert.True(quiet.Contains(new TimeOnly(23, 0)));   // início inclusivo
        Assert.True(quiet.Contains(new TimeOnly(23, 59)));
        Assert.True(quiet.Contains(new TimeOnly(0, 0)));
        Assert.False(quiet.Contains(new TimeOnly(7, 0)));   // fim exclusivo
        Assert.False(quiet.Contains(new TimeOnly(12, 0)));
    }

    [Fact]
    public void Quiet_hours_within_the_same_day_work_without_crossing_midnight()
    {
        var quiet = QuietHours.Create(true, new TimeOnly(13, 0), new TimeOnly(15, 0)).Value;

        Assert.True(quiet.Contains(new TimeOnly(14, 0)));
        Assert.False(quiet.Contains(new TimeOnly(12, 59)));
        Assert.False(quiet.Contains(new TimeOnly(15, 0)));
    }

    [Fact]
    public void Disabled_quiet_hours_never_contain_any_time()
    {
        var quiet = QuietHours.Create(false, new TimeOnly(23, 0), new TimeOnly(7, 0)).Value;

        Assert.False(quiet.Contains(new TimeOnly(2, 0)));
    }

    [Fact]
    public void Enabled_quiet_hours_need_different_start_and_end()
    {
        var error = Assert.Single(QuietHours.Create(true, new TimeOnly(8, 0), new TimeOnly(8, 0)).Errors);

        Assert.Equal("Settings.QuietHours.Window", error.Code);
        Assert.False(QuietHours.Create(false, new TimeOnly(8, 0), new TimeOnly(8, 0)).IsError);
    }

    [Fact]
    public void Daily_digest_destination_needs_kind_and_id_together()
    {
        Assert.False(DailyDigest.Create(true, new TimeOnly(8, 0), null, null).IsError);
        Assert.False(DailyDigest.Create(true, new TimeOnly(8, 0), DigestDestinationKind.Board, Guid.NewGuid()).IsError);
        Assert.True(DailyDigest.Create(true, new TimeOnly(8, 0), DigestDestinationKind.Board, null).IsError);
        Assert.True(DailyDigest.Create(true, new TimeOnly(8, 0), null, Guid.NewGuid()).IsError);
    }

    [Theory]
    [InlineData("America/Sao_Paulo", true)]
    [InlineData("UTC", true)]
    [InlineData("Europe/Lisbon", true)]
    [InlineData("America/Nao_Existe", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void Time_zone_must_be_a_known_id(string? id, bool valid)
    {
        Assert.Equal(valid, InstanceSettings.IsValidTimeZone(id));
    }

    [Fact]
    public void Update_replaces_values_and_raises_the_updated_event()
    {
        var settings = InstanceSettings.CreateDefault();

        var result = settings.Update(
            "America/Sao_Paulo",
            NewLimits(maxConcurrent: 4).Value,
            Retention.Create(30, 7).Value,
            QuietHours.Create(true, new TimeOnly(22, 0), new TimeOnly(6, 0)).Value,
            DailyDigest.Create(true, new TimeOnly(9, 0), null, null).Value);

        Assert.False(result.IsError);
        var snapshot = settings.ToSnapshot();
        Assert.Equal("America/Sao_Paulo", snapshot.TimeZoneId);
        Assert.Equal(4, snapshot.Limits.MaxConcurrentRuns);
        Assert.Equal(30, snapshot.Retention.LogDays);
        Assert.True(snapshot.QuietHours.Enabled);
        Assert.True(snapshot.DailyDigest.Enabled);
        Assert.IsType<InstanceSettingsUpdated>(Assert.Single(settings.DomainEvents));
    }

    [Fact]
    public void Update_with_unknown_time_zone_is_refused_and_keeps_the_previous_one()
    {
        var settings = InstanceSettings.CreateDefault();
        settings.Update("America/Sao_Paulo", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default);
        settings.ClearDomainEvents();

        var result = settings.Update("America/Nao_Existe", NewLimits(maxConcurrent: 9).Value, Retention.Default, QuietHours.Default, DailyDigest.Default);

        Assert.Equal("Settings.TimeZone.Invalid", Assert.Single(result.Errors).Code);
        Assert.Equal("America/Sao_Paulo", settings.TimeZoneId);
        Assert.Equal(2, settings.Limits.MaxConcurrentRuns);
        Assert.Empty(settings.DomainEvents);
    }

    [Fact]
    public void First_setup_adopts_the_operating_system_time_zone()
    {
        var settings = InstanceSettings.CreateDefault();

        settings.CompleteSetup("America/Sao_Paulo", FakeClock.DefaultNow);

        Assert.Equal("America/Sao_Paulo", settings.TimeZoneId);
        Assert.Equal(FakeClock.DefaultNow, settings.SetupCompletedAtUtc);
    }

    [Fact]
    public void Repeating_setup_keeps_the_time_zone_the_user_chose()
    {
        var settings = InstanceSettings.CreateDefault();
        settings.CompleteSetup("America/Sao_Paulo", FakeClock.DefaultNow);
        settings.Update("Europe/Lisbon", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default);

        settings.CompleteSetup("America/Sao_Paulo", FakeClock.DefaultNow.AddDays(1));

        Assert.Equal("Europe/Lisbon", settings.TimeZoneId);
        Assert.Equal(FakeClock.DefaultNow.AddDays(1), settings.SetupCompletedAtUtc);
    }

    [Fact]
    public void Setup_with_an_unusable_system_time_zone_keeps_utc()
    {
        var settings = InstanceSettings.CreateDefault();

        settings.CompleteSetup("Fuso/Desconhecido", FakeClock.DefaultNow);

        Assert.Equal("UTC", settings.TimeZoneId);
    }
}

public class InstanceSettingsAuthorNameTests
{
    private static InstanceSettings Settings() => InstanceSettings.CreateDefault();

    [Fact]
    public void Author_name_is_optional_and_trimmed()
    {
        var settings = Settings();

        Assert.Null(settings.AuthorName);
        settings.Update("UTC", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default, "  Luis  ");

        Assert.Equal("Luis", settings.AuthorName);
        Assert.Equal("Luis", settings.ToSnapshot().AuthorName);
    }

    [Fact]
    public void Blank_author_name_clears_it_and_a_document_without_it_does_not_keep_the_old_one()
    {
        var settings = Settings();
        settings.Update("UTC", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default, "Luis");

        settings.Update("UTC", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default);

        Assert.Null(settings.AuthorName);
    }

    [Fact]
    public void Author_name_above_the_limit_is_refused_and_nothing_changes()
    {
        var settings = Settings();
        settings.Update("UTC", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default, "Luis");

        var result = settings.Update("UTC", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default, new string('a', 101));

        Assert.True(result.IsError);
        Assert.Equal("Luis", settings.AuthorName);
    }
}
