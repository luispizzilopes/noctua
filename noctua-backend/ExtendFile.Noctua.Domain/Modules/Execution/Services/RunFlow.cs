using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>Consultas ao grafo de uma definição usadas pelo motor.</summary>
public static class RunFlow
{
    /// <summary>A etapa inicial: a única que nenhuma ligação alcança (RN-S14).</summary>
    public static StepDocument? EntryStep(AutomationDocument definition)
    {
        var steps = definition.Steps ?? [];
        var targets = steps.SelectMany(s => s.Links ?? []).Select(l => l.To).ToHashSet();
        return steps.FirstOrDefault(s => !targets.Contains(s.Key)) ?? steps.FirstOrDefault();
    }

    public static StepDocument? FindStep(AutomationDocument definition, string key)
        => (definition.Steps ?? []).FirstOrDefault(s => s.Key == key);

    /// <summary>
    /// O espaço de trabalho que a etapa escreve, se escrever (RN-L02): só quem altera arquivos, roda comandos ou envia
    /// código disputa o espaço; etapas só de leitura convivem.
    /// </summary>
    public static Guid? WritableWorkspace(StepDocument step)
    {
        if (step.WorkspaceId is not { } workspaceId)
            return null;

        PermissionSet permissions = step.Permissions ?? ActionTypeCatalog.Get(step.ActionType).Permissions;
        return step.Unrestricted || permissions.WriteFiles || permissions.DeleteFiles || permissions.PushCode || permissions.CanRunCommands
            ? workspaceId
            : null;
    }

}
