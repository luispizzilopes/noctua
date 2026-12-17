using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Settings.UseCases.UpdateSettings;

public class UpdateSettingsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateSettingsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<SettingsResponse>> ExecuteAsync(UpdateSettingsRequest request, CancellationToken cancellationToken = default)
    {
        var limits = Limits.Create(
            request.Limits.MinIntervalMinutes,
            request.Limits.MaxConcurrentRuns,
            request.Limits.MaxRetries,
            request.Limits.FailuresToSuspend,
            request.Limits.MaxItemsPerRepeat,
            request.Limits.MaxRedoCount,
            request.Limits.ApprovalDeadlineHours);
        var retention = Retention.Create(request.Retention.LogDays, request.Retention.NotificationDays);
        var quietHours = QuietHours.Create(request.QuietHours.Enabled, request.QuietHours.Start, request.QuietHours.End);
        var dailyDigest = DailyDigest.Create(
            request.DailyDigest.Enabled,
            request.DailyDigest.Time,
            request.DailyDigest.DestinationKind,
            request.DailyDigest.DestinationId);

        var errors = new List<Error>();
        if (limits.IsError) errors.AddRange(limits.Errors);
        if (retention.IsError) errors.AddRange(retention.Errors);
        if (quietHours.IsError) errors.AddRange(quietHours.Errors);
        if (dailyDigest.IsError) errors.AddRange(dailyDigest.Errors);
        if (errors.Count > 0)
            return errors;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetAsync(cancellationToken);
        var updated = settings.Update(request.TimeZoneId, limits.Value, retention.Value, quietHours.Value, dailyDigest.Value, request.AuthorName, request.OsAlerts);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return SettingsResponse.From(settings.ToSnapshot());
    }
}
