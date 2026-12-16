using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

/// <summary>
/// Carrega a definição que a execução usa: a da versão registrada na admissão (RN-A08, RN-A09), nunca a atual. Só a
/// execução de teste de um Rascunho, que ainda não tem versão, guarda o próprio snapshot.
/// </summary>
public class RunDefinitionLoader
{
    private readonly IUnitOfWork _unitOfWork;

    public RunDefinitionLoader(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public Task<ErrorOr<AutomationDocument>> LoadAsync(Run run, CancellationToken cancellationToken = default)
        => LoadAsync(run.AutomationId, run.AutomationVersion, run.DefinitionSnapshotJson, cancellationToken);

    public async Task<ErrorOr<AutomationDocument>> LoadAsync(
        Guid automationId, int version, string? snapshotJson, CancellationToken cancellationToken = default)
    {
        if (snapshotJson is null)
        {
            var stored = await _unitOfWork.AutomationRepository.GetVersionAsync(automationId, version, cancellationToken);
            if (stored is null)
                return RunErrors.VersionUnavailable;

            snapshotJson = stored.SnapshotJson;
        }

        var document = AutomationSnapshots.Deserialize(snapshotJson);
        return document.IsError ? RunErrors.VersionUnavailable : document.Value;
    }
}
