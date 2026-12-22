using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

/// <summary>O que uma etapa pode fazer quando é liberada por uma aprovação (RN-S27, RN-S29).</summary>
public static class ApprovalEffects
{
    /// <summary>Permissões da etapa; sem permissões próprias valem os padrões do tipo de ação.</summary>
    public static PermissionSet PermissionsOf(StepDocument step)
        => step.Permissions ?? ActionTypeCatalog.Get(step.ActionType).Permissions;

    public static bool HasExternalEffect(StepDocument step)
        => ApprovalPolicy.HasExternalEffect(step.ActionType, PermissionsOf(step), step.Unrestricted);
}
