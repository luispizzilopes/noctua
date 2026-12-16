using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.RestoreAutomationVersion;

public class RestoreAutomationVersionUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly IClock _clock;

    public RestoreAutomationVersionUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(Guid id, int number, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var version = await _unitOfWork.AutomationRepository.GetVersionAsync(id, number, cancellationToken);
        if (version is null)
            return AutomationErrors.VersionNotFound;

        var snapshot = AutomationSnapshots.Deserialize(version.SnapshotJson);
        if (snapshot.IsError)
            return snapshot.Errors;

        // Restaurar é aplicar o snapshot como uma nova edição (RN-A10): o resultado vira uma nova versão, sempre.
        var rules = await _contextFactory.BuildRulesAsync(snapshot.Value, cancellationToken);
        var restored = automation.Update(snapshot.Value, rules);
        if (restored.IsError)
            return restored.Errors;

        if (await _unitOfWork.AutomationRepository.ExistsByNameAsync(automation.Name, id, cancellationToken))
            return AutomationErrors.NameInUse;

        await _unitOfWork.AutomationRepository.AddVersionAsync(
            automation.RecordVersion(AutomationSnapshots.Serialize(automation.ToDocument()), _clock.UtcNow), cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
        return AutomationResponse.From(automation, automation.GetActivationProblems(context));
    }
}
