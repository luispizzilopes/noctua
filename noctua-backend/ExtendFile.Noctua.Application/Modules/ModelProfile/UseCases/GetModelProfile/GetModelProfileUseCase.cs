using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.GetModelProfile;

public class GetModelProfileUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetModelProfileUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<ModelProfileResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var profile = await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken);
        if (profile is null)
            return ModelProfileErrors.NotFound;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return ModelProfileResponse.From(profile, settings.DefaultModelProfileId == profile.Id);
    }
}
