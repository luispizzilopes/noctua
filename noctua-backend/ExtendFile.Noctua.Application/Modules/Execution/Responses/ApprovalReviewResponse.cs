using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.Responses;

/// <summary>O que o usuário libera ao aprovar: as permissões da etapa que vai rodar e onde ela roda (RN-S29, RN-P10).</summary>
/// <param name="ExternalEffect">A etapa escreve, apaga, roda comandos, abre PR, usa integrações, envia e-mail ou está sem restrições.</param>
public record ApprovalReviewResponse(
    Guid RunId, Guid ApprovalId, string SourceStepKey, string NextStepKey, string NextStepName, ActionType ActionType,
    bool Unrestricted, bool RepeatsPerItem, bool ExternalEffect, ReviewPermissionsResponse Permissions, ReviewWorkspaceResponse? Workspace,
    DateTime ExpiresAtUtc, ExpiryAction OnExpire, int ExtensionCount, int MaxExtensions);

public record ReviewPermissionsResponse(
    bool ReadFiles, bool WriteFiles, bool DeleteFiles, bool WebAccess, IReadOnlyList<string> AllowedSites,
    IReadOnlyList<string> AllowedCommands, IReadOnlyList<string> AllowedMcpServers, bool PushCode);

public record ReviewWorkspaceResponse(Guid Id, string Name, string Path);
