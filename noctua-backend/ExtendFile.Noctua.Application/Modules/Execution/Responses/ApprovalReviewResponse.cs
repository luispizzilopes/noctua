using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.Responses;

/// <summary>O que o usuário libera ao aprovar: as permissões da etapa que vai rodar e onde ela roda (RN-S29, RN-P10).</summary>
/// <param name="ExternalEffect">A etapa escreve, apaga, roda comandos, abre PR, usa integrações, envia e-mail, faz uma requisição HTTP ou está sem restrições.</param>
public record ApprovalReviewResponse(
    Guid RunId, Guid ApprovalId, string SourceStepKey, string NextStepKey, string NextStepName, ActionType ActionType,
    bool Unrestricted, bool RepeatsPerItem, bool ExternalEffect, ReviewPermissionsResponse Permissions, ReviewWorkspaceResponse? Workspace,
    DateTime ExpiresAtUtc, ExpiryAction OnExpire, int ExtensionCount, int MaxExtensions, ReviewHttpResponse? Http = null);

/// <summary>O efeito de uma etapa HTTP: método e host de destino, e o aviso quando a validação de TLS está desligada (RN-H13).</summary>
/// <param name="InitialMethod">Só no polling: método e host da requisição inicial, se houver (RN-H16).</param>
/// <param name="IntervalSeconds">Só no polling: o intervalo entre consultas.</param>
/// <param name="DeadlineMinutes">No polling, o prazo total da espera; no callback, o prazo para o serviço chamar.</param>
/// <param name="Callback">Só no callback: o serviço chama de volta, e a revisão mostra se a URL pública está configurada (RN-H29).</param>
/// <param name="PublicUrlConfigured">Só no callback: sem URL pública, serviços externos não alcançam o endereço de callback (RN-H37).</param>
public record ReviewHttpResponse(
    string Method, string Host, bool TlsVerificationDisabled, string? InitialMethod = null, string? InitialHost = null,
    int? IntervalSeconds = null, int? DeadlineMinutes = null, bool Callback = false, bool? PublicUrlConfigured = null);

public record ReviewPermissionsResponse(
    bool ReadFiles, bool WriteFiles, bool DeleteFiles, bool WebAccess, IReadOnlyList<string> AllowedSites,
    IReadOnlyList<string> AllowedCommands, IReadOnlyList<string> AllowedMcpServers, bool PushCode);

public record ReviewWorkspaceResponse(Guid Id, string Name, string Path);
