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

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.ActivateAutomation;

public class ActivateAutomationUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly IClock _clock;

    public ActivateAutomationUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
        var result = automation.Activate(context);
        if (result.IsError)
            return result.Errors;

        // A primeira ativação registra a versão 1; as seguintes, só se a definição mudou desde a última versão.
        var snapshot = AutomationSnapshots.Serialize(automation.ToDocument());
        var latest = automation.CurrentVersion == 0
            ? null
            : await _unitOfWork.AutomationRepository.GetVersionAsync(id, automation.CurrentVersion, cancellationToken);
        if (latest is null || latest.SnapshotJson != snapshot)
            await _unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion(snapshot, _clock.UtcNow), cancellationToken);

        await _unitOfWork.CommitAsync(cancellationToken);

        return AutomationResponse.From(automation, []);
    }
}
