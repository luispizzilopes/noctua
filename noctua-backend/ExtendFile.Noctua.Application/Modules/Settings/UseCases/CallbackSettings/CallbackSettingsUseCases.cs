using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateCallbackSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Settings.UseCases.CallbackSettings;

public class GetCallbackSettingsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILocalEndpoint _local;

    public GetCallbackSettingsUseCase(IUnitOfWork unitOfWork, ILocalEndpoint local)
    {
        _unitOfWork = unitOfWork;
        _local = local;
    }

    public async Task<ErrorOr<CallbackSettingsResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return CallbackSettingsResponse.From(settings.CallbackConfig, _local.BaseUrl);
    }
}

public class UpdateCallbackSettingsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILocalEndpoint _local;

    public UpdateCallbackSettingsUseCase(IUnitOfWork unitOfWork, ILocalEndpoint local)
    {
        _unitOfWork = unitOfWork;
        _local = local;
    }

    public async Task<ErrorOr<CallbackSettingsResponse>> ExecuteAsync(UpdateCallbackSettingsRequest request, CancellationToken cancellationToken = default)
    {
        var created = Domain.Modules.Settings.ValueObjects.CallbackSettings.Create(
            request.PublicBaseUrl, request.MaxBodyBytes, request.MaxPerTokenPerMinute, request.MaxPerOriginPerMinute,
            request.DefaultDeadlineMinutes, request.MaxDeadlineMinutes);
        if (created.IsError)
            return created.Errors;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetAsync(cancellationToken);
        var updated = settings.SetCallbackSettings(created.Value);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return CallbackSettingsResponse.From(settings.Callback, _local.BaseUrl);
    }
}
