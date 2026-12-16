using ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateSettings;

public class UpdateSettingsCommandValidator : AbstractValidator<UpdateSettingsCommand>
{
    public UpdateSettingsCommandValidator()
    {
        RuleFor(x => x.Request.TimeZoneId)
            .Must(InstanceSettings.IsValidTimeZone)
            .WithMessage(SettingsErrors.InvalidTimeZone.Description);

        RuleFor(x => x.Request.AuthorName)
            .MaximumLength(SettingsRanges.AuthorNameMaxLength)
            .WithMessage(SettingsErrors.AuthorName.Description);

        RuleFor(x => x.Request.Limits)
            .NotNull().WithMessage("Os limites são obrigatórios.")
            .DependentRules(() =>
            {
                RuleFor(x => x.Request.Limits.MinIntervalMinutes)
                    .GreaterThanOrEqualTo(SettingsRanges.MinIntervalMinutesMin)
                    .WithMessage(SettingsErrors.MinIntervalMinutes.Description);
                RuleFor(x => x.Request.Limits.MaxConcurrentRuns)
                    .InclusiveBetween(SettingsRanges.MaxConcurrentRunsMin, SettingsRanges.MaxConcurrentRunsMax)
                    .WithMessage(SettingsErrors.MaxConcurrentRuns.Description);
                RuleFor(x => x.Request.Limits.MaxRetries)
                    .InclusiveBetween(SettingsRanges.MaxRetriesMin, SettingsRanges.MaxRetriesMax)
                    .WithMessage(SettingsErrors.MaxRetries.Description);
                RuleFor(x => x.Request.Limits.FailuresToSuspend)
                    .GreaterThanOrEqualTo(SettingsRanges.FailuresToSuspendMin)
                    .WithMessage(SettingsErrors.FailuresToSuspend.Description);
                RuleFor(x => x.Request.Limits.MaxItemsPerRepeat)
                    .InclusiveBetween(SettingsRanges.MaxItemsPerRepeatMin, SettingsRanges.MaxItemsPerRepeatMax)
                    .WithMessage(SettingsErrors.MaxItemsPerRepeat.Description);
                RuleFor(x => x.Request.Limits.MaxRedoCount)
                    .InclusiveBetween(SettingsRanges.MaxRedoCountMin, SettingsRanges.MaxRedoCountMax)
                    .WithMessage(SettingsErrors.MaxRedoCount.Description);
                RuleFor(x => x.Request.Limits.ApprovalDeadlineHours)
                    .InclusiveBetween(SettingsRanges.ApprovalDeadlineHoursMin, SettingsRanges.ApprovalDeadlineHoursMax)
                    .WithMessage(SettingsErrors.ApprovalDeadlineHours.Description);
            });

        RuleFor(x => x.Request.Retention)
            .NotNull().WithMessage("As retenções são obrigatórias.")
            .DependentRules(() =>
            {
                RuleFor(x => x.Request.Retention.LogDays)
                    .GreaterThanOrEqualTo(SettingsRanges.RetentionDaysMin)
                    .WithMessage(SettingsErrors.LogRetentionDays.Description);
                RuleFor(x => x.Request.Retention.NotificationDays)
                    .GreaterThanOrEqualTo(SettingsRanges.RetentionDaysMin)
                    .WithMessage(SettingsErrors.NotificationRetentionDays.Description);
            });

        RuleFor(x => x.Request.QuietHours)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("O horário de silêncio é obrigatório.")
            .Must(quiet => !quiet.Enabled || quiet.Start != quiet.End)
            .WithMessage(SettingsErrors.QuietHoursEmptyWindow.Description);

        RuleFor(x => x.Request.DailyDigest)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("O resumo diário é obrigatório.")
            .Must(digest => digest.DestinationKind.HasValue == digest.DestinationId.HasValue)
            .WithMessage(SettingsErrors.DigestDestinationIncomplete.Description);
    }
}
