using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Services;

/// <summary>
/// Regra de versionamento (RN-A08) para mudanças que não passam pela edição da definição, como etiquetar em lote: só
/// automações já ativadas alguma vez guardam versões, e só quando a definição de fato mudou.
/// </summary>
public class AutomationVersioning
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public AutomationVersioning(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public string Snapshot(AutomationAggregate automation) => AutomationSnapshots.Serialize(automation.ToDocument());

    /// <summary>Registra uma nova versão se a definição mudou em relação a <paramref name="before"/>.</summary>
    public async Task RecordIfChangedAsync(AutomationAggregate automation, string before, CancellationToken cancellationToken)
    {
        var after = Snapshot(automation);
        if (automation.EverActivated && after != before)
            await _unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion(after, _clock.UtcNow), cancellationToken);
    }

    /// <summary>Depois de ativar: a primeira ativação registra a versão 1; as seguintes, só se a definição mudou desde a última versão.</summary>
    public async Task RecordActivationAsync(AutomationAggregate automation, CancellationToken cancellationToken)
    {
        var snapshot = Snapshot(automation);
        var latest = automation.CurrentVersion == 0
            ? null
            : await _unitOfWork.AutomationRepository.GetVersionAsync(automation.Id, automation.CurrentVersion, cancellationToken);
        if (latest is null || latest.SnapshotJson != snapshot)
            await _unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion(snapshot, _clock.UtcNow), cancellationToken);
    }
}
