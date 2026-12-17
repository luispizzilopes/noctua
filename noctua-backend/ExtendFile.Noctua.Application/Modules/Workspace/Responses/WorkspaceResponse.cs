using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Responses;

/// <param name="Available">A pasta existe e pode ser lida agora; falso se foi apagada ou movida fora do Noctua.</param>
public record WorkspaceResponse(
    Guid Id,
    string Name,
    string? Description,
    string Path,
    WorkspaceKind Kind,
    string? BaseBranch,
    LocalChangesPolicy LocalChangesPolicy,
    bool Available,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static WorkspaceResponse From(WorkspaceAggregate workspace, bool available) => new(
        workspace.Id,
        workspace.Name,
        workspace.Description,
        workspace.Path,
        workspace.Kind,
        workspace.BaseBranch,
        workspace.LocalChangesPolicy,
        available,
        workspace.CreatedAtUtc,
        workspace.UpdatedAtUtc);
}

/// <param name="Path">Nulo quando a pessoa cancelou a escolha.</param>
public record PickedFolderResponse(string? Path);

/// <summary>O que o Noctua enxerga na pasta: se tem <c>.git</c> ela é um repositório e já vem com as branches.</summary>
public record WorkspacePathInfoResponse(
    string Path,
    string SuggestedName,
    WorkspaceKind Kind,
    string? DefaultBranch,
    IReadOnlyList<string> Branches);
