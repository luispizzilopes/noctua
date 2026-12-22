using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// Como uma aprovação se comporta ao vencer o prazo e quantas vezes pode ser prorrogada (RN-S26, RN-S28). Vive na ligação
/// que exige a aprovação, então mudar a política gera nova versão da automação (RN-A08).
/// </summary>
public sealed record ApprovalPolicy(ExpiryAction OnExpire = ExpiryAction.Expire, int MaxExtensions = ApprovalPolicy.DefaultMaxExtensions)
{
    public const int DefaultMaxExtensions = 3;
    public const int MaxExtensionsLimit = 10;

    public static ApprovalPolicy Default { get; } = new();

    public bool IsDefault => this == Default;

    /// <summary>Só uma etapa sem efeito externo pode seguir sozinha (RN-S27): nada de escrita, exclusão, comandos, PR, integrações,
    /// e-mail, requisição HTTP (RN-H13) nem modo "sem restrições". Pesquisa e leitura na web continuam permitidas.</summary>
    public static bool HasExternalEffect(ActionType actionType, PermissionSet permissions, bool unrestricted)
        => unrestricted
           || actionType == ActionType.Email
           || actionType == ActionType.Http
           || actionType == ActionType.HttpPolling
           || actionType == ActionType.HttpCallback
           || permissions.WriteFiles
           || permissions.DeleteFiles
           || permissions.CanRunCommands
           || permissions.PushCode
           || permissions.AllowedMcpServers.Count > 0;

    /// <summary>Confere a política contra a etapa de destino da ligação. <paramref name="path"/> é o caminho do campo da ligação.</summary>
    public List<Error> ValidateFor(string targetName, ActionType actionType, PermissionSet permissions, bool unrestricted, string path)
    {
        var errors = new List<Error>();

        if (!Enum.IsDefined(OnExpire))
            errors.Add(AutomationErrors.Invalid($"{path}.onExpire", "A ação ao expirar é inválida."));

        if (MaxExtensions is < 0 or > MaxExtensionsLimit)
            errors.Add(AutomationErrors.Invalid($"{path}.maxExtensions", $"O limite de prorrogações deve estar entre 0 e {MaxExtensionsLimit}."));

        if (OnExpire == ExpiryAction.Continue && HasExternalEffect(actionType, permissions, unrestricted))
            errors.Add(AutomationErrors.Invalid($"{path}.onExpire",
                $"A etapa \"{targetName}\" tem efeito externo (escreve, roda comandos, abre PR, usa integrações, envia e-mail ou faz uma requisição HTTP) e não pode seguir sozinha: use \"expirar\"."));

        return errors;
    }
}
