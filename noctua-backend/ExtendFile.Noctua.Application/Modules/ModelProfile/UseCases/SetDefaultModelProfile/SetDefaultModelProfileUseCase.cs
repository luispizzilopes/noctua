using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.SetDefaultModelProfile;

public class SetDefaultModelProfileUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public SetDefaultModelProfileUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<ModelProfileResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var profile = await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken);
        if (profile is null)
            return ModelProfileErrors.NotFound;

        var settings = await _unitOfWork.InstanceSettingsRepository.GetAsync(cancellationToken);
        if (settings.DefaultModelProfileId != id)
        {
            settings.SetDefaultModelProfile(id);
            await _unitOfWork.CommitAsync(cancellationToken);
        }

        return ModelProfileResponse.From(profile, isDefault: true);
    }
}
