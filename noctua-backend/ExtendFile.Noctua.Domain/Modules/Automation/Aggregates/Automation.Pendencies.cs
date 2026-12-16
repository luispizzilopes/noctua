using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

public partial class Automation
{
    /// <summary>Registra as pendências deixadas pela importação, no lugar das que existiam.</summary>
    public void SetPendencies(IEnumerable<PendencySpec> pendencies, DateTime nowUtc)
    {
        _pendencies.Clear();
        _pendencies.AddRange(pendencies.Select(spec => new AutomationPendency(spec)));
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>
    /// Associa o espaço de trabalho à pendência: as etapas afetadas passam a usá-lo e a pendência some. O espaço precisa
    /// existir, estar disponível e ser do tipo esperado (repositório onde se espera repositório).
    /// </summary>
    public ErrorOr<Success> ResolveWorkspacePendency(Guid pendencyId, Guid workspaceId, WorkspaceInfo? workspace, DateTime nowUtc)
    {
        if (IsArchivedOrDeleted())
            return AutomationErrors.Archived;

        var pendency = _pendencies.FirstOrDefault(p => p.Id == pendencyId);
        if (pendency is null)
            return AutomationErrors.PendencyNotFound;
        if (pendency.Kind != PendencyKind.Workspace)
            return AutomationErrors.Invalid("workspaceId", "Essa pendência não é de espaço de trabalho.");
        if (workspace is null || !workspace.Available)
            return AutomationErrors.Invalid("workspaceId", "O espaço de trabalho não existe ou não está disponível.");
        if (pendency.Expects == WorkspaceKind.Repository && workspace.Kind != WorkspaceKind.Repository)
            return AutomationErrors.Invalid("workspaceId", $"A pendência espera um repositório, mas \"{workspace.Name}\" é uma pasta.");

        foreach (var step in _steps.Where(s => pendency.StepKeys.Contains(s.Key)))
            step.AssignWorkspace(workspaceId);

        _pendencies.Remove(pendency);
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>Confirma que o segredo existe no cofre local; quem chama verifica a existência (o valor nunca passa por aqui).</summary>
    public ErrorOr<Success> ResolveSecretPendency(Guid pendencyId, bool secretExists, DateTime nowUtc)
    {
        if (IsArchivedOrDeleted())
            return AutomationErrors.Archived;

        var pendency = _pendencies.FirstOrDefault(p => p.Id == pendencyId);
        if (pendency is null)
            return AutomationErrors.PendencyNotFound;
        if (pendency.Kind != PendencyKind.Secret)
            return AutomationErrors.Invalid("pendency", "Essa pendência não é de segredo.");
        if (!secretExists)
            return AutomationErrors.Invalid("pendency", $"O segredo {pendency.Key} ainda não existe no cofre: cadastre-o antes de resolver.");

        _pendencies.Remove(pendency);
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    /// <summary>
    /// Depois de uma edição: pendências de espaço seguem só nas etapas que ainda existem e ainda estão sem espaço
    /// (chaves renomeadas acompanham a etapa); pendências de segredo somem quando nenhuma instrução o cita mais.
    /// </summary>
    private void PrunePendencies(IReadOnlyDictionary<string, string> renamedKeys)
    {
        var referenced = _steps.SelectMany(s => SecretReferences.Extract(s.Instruction)).ToHashSet();

        foreach (var pendency in _pendencies.ToList())
        {
            if (pendency.Kind == PendencyKind.Secret)
            {
                if (!referenced.Contains(pendency.Key))
                    _pendencies.Remove(pendency);
                continue;
            }

            var keys = pendency.StepKeys
                .Select(key => renamedKeys.TryGetValue(key, out var renamed) ? renamed : key)
                .Where(key => _steps.Any(s => s.Key == key && s.WorkspaceId is null))
                .ToList();

            if (keys.Count == 0)
                _pendencies.Remove(pendency);
            else
                pendency.SetStepKeys(keys);
        }
    }
}
