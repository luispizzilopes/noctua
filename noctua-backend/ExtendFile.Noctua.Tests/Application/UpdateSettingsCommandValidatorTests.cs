using ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateSettings;
using ExtendFile.Noctua.Domain.Modules.Settings.Enums;

namespace ExtendFile.Noctua.Tests.Application;

public class UpdateSettingsCommandValidatorTests
{
    private readonly UpdateSettingsCommandValidator _validator = new();

    private static UpdateSettingsRequest Valid() => new(
        "America/Sao_Paulo",
        new LimitsRequest(5, 2, 3, 5, 5, 3, 24),
        new RetentionRequest(90, 30),
        new QuietHoursRequest(true, new TimeOnly(23, 0), new TimeOnly(7, 0)),
        new DailyDigestRequest(false, new TimeOnly(8, 0), null, null));

    private Dictionary<string, string> Errors(UpdateSettingsRequest request)
        => _validator.Validate(new UpdateSettingsCommand(request)).Errors
            .ToDictionary(e => e.PropertyName, e => e.ErrorMessage);

    [Fact]
    public void Valid_document_passes()
    {
        Assert.Empty(Errors(Valid()));
    }

    [Fact]
    public void Unknown_time_zone_fails_with_a_portuguese_message()
    {
        var errors = Errors(Valid() with { TimeZoneId = "America/Nao_Existe" });

        Assert.Contains("Fuso horário inválido", errors["Request.TimeZoneId"]);
    }

    [Theory]
    [InlineData(0, 2, 3, 5, 5, 3, 24, "Request.Limits.MinIntervalMinutes")]
    [InlineData(5, 50, 3, 5, 5, 3, 24, "Request.Limits.MaxConcurrentRuns")]
    [InlineData(5, 2, 11, 5, 5, 3, 24, "Request.Limits.MaxRetries")]
    [InlineData(5, 2, 3, 0, 5, 3, 24, "Request.Limits.FailuresToSuspend")]
    [InlineData(5, 2, 3, 5, 101, 3, 24, "Request.Limits.MaxItemsPerRepeat")]
    [InlineData(5, 2, 3, 5, 5, 11, 24, "Request.Limits.MaxRedoCount")]
    [InlineData(5, 2, 3, 5, 5, 3, 721, "Request.Limits.ApprovalDeadlineHours")]
    public void Each_limit_outside_its_range_fails_on_its_own_field(
        int min, int concurrent, int retries, int failures, int items, int redo, int deadline, string field)
    {
        var request = Valid() with { Limits = new LimitsRequest(min, concurrent, retries, failures, items, redo, deadline) };

        var errors = Errors(request);

        Assert.Equal(field, Assert.Single(errors).Key);
    }

    [Fact]
    public void Retention_below_one_day_fails()
    {
        var errors = Errors(Valid() with { Retention = new RetentionRequest(0, 0) });

        Assert.True(errors.ContainsKey("Request.Retention.LogDays"));
        Assert.True(errors.ContainsKey("Request.Retention.NotificationDays"));
    }

    [Fact]
    public void Enabled_quiet_hours_with_equal_start_and_end_fail_but_disabled_ones_do_not()
    {
        var equal = new QuietHoursRequest(true, new TimeOnly(8, 0), new TimeOnly(8, 0));

        Assert.True(Errors(Valid() with { QuietHours = equal }).ContainsKey("Request.QuietHours"));
        Assert.Empty(Errors(Valid() with { QuietHours = equal with { Enabled = false } }));
    }

    [Fact]
    public void Digest_destination_must_be_complete()
    {
        var onlyKind = new DailyDigestRequest(true, new TimeOnly(8, 0), DigestDestinationKind.Board, null);

        Assert.True(Errors(Valid() with { DailyDigest = onlyKind }).ContainsKey("Request.DailyDigest"));
    }

    [Fact]
    public void Missing_sections_fail_instead_of_throwing()
    {
        var request = Valid() with { Limits = null!, Retention = null!, QuietHours = null!, DailyDigest = null! };

        var errors = Errors(request);

        Assert.True(errors.ContainsKey("Request.Limits"));
        Assert.True(errors.ContainsKey("Request.Retention"));
        Assert.True(errors.ContainsKey("Request.QuietHours"));
        Assert.True(errors.ContainsKey("Request.DailyDigest"));
    }
}
