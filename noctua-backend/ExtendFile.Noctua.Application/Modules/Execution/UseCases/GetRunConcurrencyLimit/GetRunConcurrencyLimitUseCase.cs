using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetRunConcurrencyLimit;

public class GetRunConcurrencyLimitUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetRunConcurrencyLimitUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<int>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return settings.Limits.MaxConcurrentRuns;
    }
}
