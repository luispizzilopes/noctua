using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateHttpHosts;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Settings.UseCases.UpdateHttpHosts;

public class UpdateHttpHostsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public UpdateHttpHostsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<HttpHostsResponse>> ExecuteAsync(UpdateHttpHostsRequest request, CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetAsync(cancellationToken);
        var updated = settings.SetHttpHostAllowlist(request.Hosts);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return new HttpHostsResponse(settings.HttpHostAllowlist);
    }
}
