using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.DeleteModelProfile;

public class DeleteModelProfileUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IModelProfileUsageChecker _usageChecker;

    public DeleteModelProfileUseCase(IUnitOfWork unitOfWork, IModelProfileUsageChecker usageChecker)
    {
        _unitOfWork = unitOfWork;
        _usageChecker = usageChecker;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var profile = await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken);
        if (profile is null)
            return ModelProfileErrors.NotFound;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        if (settings.DefaultModelProfileId == id)
            return ModelProfileErrors.IsDefault;

        var usages = await _usageChecker.GetUsagesAsync(id, cancellationToken);
        if (usages.Count > 0)
            return ModelProfileErrors.InUse(usages.Select(usage => usage.ToString()));

        _unitOfWork.ModelProfileRepository.Remove(profile);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
