using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.UpdateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.UpdateModelProfile;

public class UpdateModelProfileUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public UpdateModelProfileUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<ModelProfileResponse>> ExecuteAsync(Guid id, UpdateModelProfileRequest request, CancellationToken cancellationToken = default)
    {
        var profile = await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken);
        if (profile is null)
            return ModelProfileErrors.NotFound;

        var updated = profile.Update(
            request.Name, request.Provider, request.Model, request.Effort, request.MaxTurns, request.FallbackModel, _clock.UtcNow);
        if (updated.IsError)
            return updated.Errors;

        if (await _unitOfWork.ModelProfileRepository.ExistsByNameAsync(profile.Name, id, cancellationToken))
            return ModelProfileErrors.NameInUse;

        await _unitOfWork.CommitAsync(cancellationToken);

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return ModelProfileResponse.From(profile, settings.DefaultModelProfileId == profile.Id);
    }
}
