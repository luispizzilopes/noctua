using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

/// <summary>O que uma etapa pode fazer quando é liberada por uma aprovação (RN-S27, RN-S29).</summary>
public static class ApprovalEffects
{
    /// <summary>Permissões da etapa; sem permissões próprias valem os padrões do tipo de ação.</summary>
    public static PermissionSet PermissionsOf(StepDocument step)
        => step.Permissions ?? ActionTypeCatalog.Get(step.ActionType).Permissions;

    /// <summary>Método e host da requisição de uma etapa HTTP (RN-H13). O host vem do texto da URL; se for definido por um marcador, avisa isso.</summary>
    public static ReviewHttpResponse? HttpOf(StepDocument step, bool publicUrlConfigured = false)
    {
        if (step is { ActionType: ActionType.HttpCallback, Callback: { } callback })
            return new ReviewHttpResponse(
                callback.Request.Method.ToString().ToUpperInvariant(), HostOf(callback.Request), !callback.Request.VerifyTls,
                DeadlineMinutes: callback.DeadlineMinutes, Callback: true, PublicUrlConfigured: publicUrlConfigured);

        if (step is { ActionType: ActionType.HttpPolling, Polling: { } polling })
            return new ReviewHttpResponse(
                polling.Poll.Method.ToString().ToUpperInvariant(), HostOf(polling.Poll), !polling.Poll.VerifyTls
                                                                                             || polling.Initial is { VerifyTls: false },
                polling.Initial?.Method.ToString().ToUpperInvariant(), polling.Initial is null ? null : HostOf(polling.Initial),
                polling.IntervalSeconds, polling.DeadlineMinutes);

        if (step.ActionType != ActionType.Http || step.Http is not { } http)
            return null;

        return new ReviewHttpResponse(http.Method.ToString().ToUpperInvariant(), HostOf(http), !http.VerifyTls);
    }

    private static string HostOf(StepHttp http)
    {
        var url = http.Url.Trim();
        var scheme = url.IndexOf("://", StringComparison.Ordinal);
        var authority = scheme < 0 ? url : url[(scheme + 3)..];
        authority = authority.Split('/', '?', '#')[0];
        var at = authority.LastIndexOf('@');
        if (at >= 0)
            authority = authority[(at + 1)..];

        return authority.Length == 0 ? "(sem URL)"
            : authority.Contains('{') ? "(definido por marcador na execução)"
            : authority;
    }

    public static bool HasExternalEffect(StepDocument step)
        => ApprovalPolicy.HasExternalEffect(step.ActionType, PermissionsOf(step), step.Unrestricted);
}
