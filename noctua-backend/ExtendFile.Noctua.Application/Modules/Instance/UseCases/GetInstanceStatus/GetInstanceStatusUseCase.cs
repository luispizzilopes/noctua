using ErrorOr;
using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstanceStatus;

public class GetInstanceStatusUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IInstanceEnvironment _environment;

    public GetInstanceStatusUseCase(IUnitOfWork unitOfWork, IInstanceEnvironment environment)
    {
        _unitOfWork = unitOfWork;
        _environment = environment;
    }

    public async Task<ErrorOr<InstanceStatusResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return new InstanceStatusResponse(ApplicationVersion.Current, _environment.DataFolder, settings.TimeZoneId);
    }
}
