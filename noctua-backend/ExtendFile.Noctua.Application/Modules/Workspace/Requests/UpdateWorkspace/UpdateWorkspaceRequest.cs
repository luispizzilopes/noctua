using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.Workspace.Requests.UpdateWorkspace;

/// <summary>Documento completo: o caminho é verificado de novo, como no cadastro.</summary>
/// <param name="LocalChangesPolicy">Ausente ou nulo: mantém a política atual.</param>
public record UpdateWorkspaceRequest(
    string Name,
    string Path,
    string? Description,
    string? BaseBranch,
    LocalChangesPolicy? LocalChangesPolicy = null);
