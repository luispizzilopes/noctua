using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.CreateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.CreateModelProfile;

public class CreateModelProfileUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public CreateModelProfileUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<ModelProfileResponse>> ExecuteAsync(CreateModelProfileRequest request, CancellationToken cancellationToken = default)
    {
        // Erros de entrada (400) antes dos conflitos (409).
        var profile = ModelProfileAggregate.Create(
            request.Name, request.Provider, request.Model, request.Effort, request.MaxTurns, request.FallbackModel, _clock.UtcNow);
        if (profile.IsError)
            return profile.Errors;

        if (await _unitOfWork.ModelProfileRepository.ExistsByNameAsync(profile.Value.Name, null, cancellationToken))
            return ModelProfileErrors.NameInUse;

        await _unitOfWork.ModelProfileRepository.AddAsync(profile.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return ModelProfileResponse.From(profile.Value, isDefault: false);
    }
}
