using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Settings.UseCases.GetHttpHosts;

public class GetHttpHostsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetHttpHostsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<HttpHostsResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return new HttpHostsResponse(settings.HttpHosts);
    }
}
