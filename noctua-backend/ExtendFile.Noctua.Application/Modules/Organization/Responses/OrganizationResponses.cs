using ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;

namespace ExtendFile.Noctua.Application.Modules.Organization.Responses;

public record FolderResponse(Guid Id, string Name, Guid? ParentId, string Path, int Depth)
{
    public static FolderResponse From(Folder folder) => new(folder.Id, folder.Name, folder.ParentId, folder.Path, folder.Depth);
}

/// <param name="AutomationCount">Automações direto nesta pasta.</param>
/// <param name="TotalAutomationCount">Nesta pasta e em todas as subpastas.</param>
public record FolderNodeResponse(
    Guid Id, string Name, Guid? ParentId, string Path, int Depth,
    int AutomationCount, int TotalAutomationCount, IReadOnlyList<FolderNodeResponse> Children);

/// <param name="Folders">Pastas da raiz, cada uma com as subpastas dentro.</param>
/// <param name="UnfiledCount">Automações sem pasta.</param>
/// <param name="TotalCount">Todas as automações.</param>
public record FolderTreeResponse(IReadOnlyList<FolderNodeResponse> Folders, int UnfiledCount, int TotalCount);

/// <param name="MovedTo">A pasta para onde subiu o conteúdo; nulo = raiz.</param>
public record DeleteFolderResponse(Guid? MovedTo, int MovedAutomations, int MovedFolders);

public record TagResponse(Guid Id, string Name, string? Color, int AutomationCount)
{
    public static TagResponse From(TagUsage usage) => new(usage.Tag.Id, usage.Tag.Name, usage.Tag.Color, usage.AutomationCount);
}

public enum BulkOutcome
{
    /// <summary>A mudança foi feita.</summary>
    Done = 1,

    /// <summary>Já estava como pedido, ou a ação não se aplica ao estado dela; nada mudou.</summary>
    Skipped = 2,

    /// <summary>Recusada por regra de negócio; <c>Message</c> diz o motivo.</summary>
    Failed = 3
}

public record BulkItemResult(Guid AutomationId, string Name, BulkOutcome Outcome, string? Message = null);

public record BulkAutomationResponse(int Total, int Done, int Skipped, int Failed, IReadOnlyList<BulkItemResult> Items);
