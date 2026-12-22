namespace ExtendFile.Noctua.Application.Modules.Organization.Requests;

/// <param name="ParentId">Pasta pai; nulo cria na raiz.</param>
public record CreateFolderRequest(string? Name, Guid? ParentId = null);

public record RenameFolderRequest(string? Name);

/// <param name="ParentId">Nova pasta pai; nulo move para a raiz.</param>
public record MoveFolderRequest(Guid? ParentId = null);

/// <param name="Name">Nome novo; nulo mantém.</param>
/// <param name="Color">Cor <c>#RRGGBB</c>; texto vazio remove a cor; nulo mantém.</param>
public record UpdateTagRequest(string? Name = null, string? Color = null);

/// <param name="TargetId">Etiqueta que fica; a do caminho da rota é a que some.</param>
public record MergeTagRequest(Guid TargetId);

public enum BulkSelectorKind
{
    /// <summary>Automações escolhidas pelo id.</summary>
    Ids = 1,

    /// <summary>Todas as automações de uma pasta.</summary>
    Folder = 2,

    /// <summary>Todas as automações com uma etiqueta.</summary>
    Tag = 3
}

public enum BulkActionKind
{
    Activate = 1,
    Pause = 2,
    Move = 3,
    AddTag = 4,
    RemoveTag = 5
}

/// <param name="Ids">Seleção explícita (<see cref="BulkSelectorKind.Ids"/>).</param>
/// <param name="FolderId">Pasta (<see cref="BulkSelectorKind.Folder"/>).</param>
/// <param name="IncludeSubfolders">Com a pasta, inclui as subpastas.</param>
/// <param name="TagId">Etiqueta (<see cref="BulkSelectorKind.Tag"/>).</param>
public record BulkSelector(
    BulkSelectorKind Kind, IReadOnlyList<Guid>? Ids = null, Guid? FolderId = null, bool IncludeSubfolders = true, Guid? TagId = null);

/// <param name="FolderId">Mover: pasta de destino; nulo = raiz.</param>
/// <param name="Tag">Etiquetar: nome da etiqueta (criada se não existir ao adicionar).</param>
public record BulkAction(BulkActionKind Kind, Guid? FolderId = null, string? Tag = null);

public record BulkAutomationRequest(BulkSelector Selector, BulkAction Action);
