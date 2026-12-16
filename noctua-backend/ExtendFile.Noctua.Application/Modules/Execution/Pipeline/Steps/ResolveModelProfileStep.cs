using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Services;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>Escolhe o perfil de modelo da etapa: etapa → automação → padrão da instância (RN-M02).</summary>
public sealed class ResolveModelProfileStep : IStepPipelineStep
{
    private readonly IUnitOfWork _unitOfWork;

    public ResolveModelProfileStep(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        var resolved = ModelProfileResolver.Resolve(
            await LoadAsync(context.Request.Step.ModelProfileId, cancellationToken),
            await LoadAsync(context.Request.Definition.ModelProfileId, cancellationToken),
            await LoadAsync(settings.DefaultModelProfileId, cancellationToken));

        if (resolved.IsError)
            return StepFailures.Configuration(context, resolved.FirstError.Description);

        context.Model = resolved.Value;
        context.CurrentModel = resolved.Value.Model;
        context.Warning = resolved.Value.Warning;
        context.Log.Add("model", new { model = resolved.Value.Model, fallback = resolved.Value.Fallback, profile = resolved.Value.Profile.Name });
        return null;
    }

    private async Task<ModelProfileAggregate?> LoadAsync(Guid? id, CancellationToken cancellationToken)
        => id is { } value ? await _unitOfWork.ModelProfileRepository.GetByIdAsync(value, cancellationToken) : null;
}
