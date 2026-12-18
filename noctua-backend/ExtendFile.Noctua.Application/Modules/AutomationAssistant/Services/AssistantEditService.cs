using System.Text;
using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>Um espaço de trabalho que a automação já usa; a chave no arquivo é o nome dele.</summary>
public sealed record EditWorkspace(Guid Id, string Path);

/// <param name="CurrentFile">A automação como está hoje, no formato de importação (sem caminhos, ids ou segredos).</param>
/// <param name="Workspaces">Os espaços já ligados às etapas, por chave: não precisam ser informados de novo.</param>
public sealed record EditTarget(Guid AutomationId, string Name, string CurrentFile, IReadOnlyDictionary<string, EditWorkspace> Workspaces);

/// <summary>
/// Prepara a edição por conversa (RN-I10): a automação existente é exportada no mesmo formato que o Claude devolve, para ele
/// alterar só o que a pessoa pediu. O arquivo não leva caminhos nem segredos, então nada local sai daqui (RN-A13).
/// </summary>
public class AssistantEditService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly PortabilityExporter _exporter;

    public AssistantEditService(IUnitOfWork unitOfWork, PortabilityExporter exporter)
    {
        _unitOfWork = unitOfWork;
        _exporter = exporter;
    }

    public async Task<ErrorOr<EditTarget>> LoadAsync(Guid automationId, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var exported = await _exporter.ExportAsync(new ExportPackageRequest([automationId]), cancellationToken);
        if (exported.IsError)
            return exported.Errors;

        var workspaces = new Dictionary<string, EditWorkspace>(StringComparer.OrdinalIgnoreCase);
        foreach (var workspaceId in automation.Steps.Where(s => s.WorkspaceId is not null).Select(s => s.WorkspaceId!.Value).Distinct())
        {
            var workspace = await _unitOfWork.WorkspaceRepository.GetByIdAsync(workspaceId, cancellationToken);
            if (workspace is not null)
                workspaces[workspace.Name] = new EditWorkspace(workspace.Id, workspace.Path);
        }

        return new EditTarget(automation.Id, automation.Name, Encoding.UTF8.GetString(exported.Value.Content), workspaces);
    }
}
