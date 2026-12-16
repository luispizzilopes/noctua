using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Requests.CreateWorkspace;

/// <param name="Path">Caminho absoluto de uma pasta existente.</param>
/// <param name="BaseBranch">Só para repositórios; sem ela vale a branch padrão do repositório.</param>
/// <param name="LocalChangesPolicy">Ausente ou nulo: <see cref="Domain.Modules.Workspace.Enums.LocalChangesPolicy.IsolatedCopy"/>.</param>
public record CreateWorkspaceRequest(
    string Name,
    string Path,
    string? Description,
    string? BaseBranch,
    LocalChangesPolicy? LocalChangesPolicy = null);
