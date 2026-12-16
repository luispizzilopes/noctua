namespace ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

public enum WorkspaceKind
{
    /// <summary>Pasta comum.</summary>
    Folder = 1,

    /// <summary>Repositório git: aceita branch base e política para alterações locais.</summary>
    Repository = 2
}
