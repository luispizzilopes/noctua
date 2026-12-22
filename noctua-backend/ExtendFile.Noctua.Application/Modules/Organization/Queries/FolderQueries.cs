using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Organization.Queries;

/// <summary>A árvore de pastas com a contagem de automações, numa só consulta de pastas (RN-A17).</summary>
public record ListFoldersQuery : IRequest<ErrorOr<FolderTreeResponse>>;

public class ListFoldersQueryHandler : IRequestHandler<ListFoldersQuery, ErrorOr<FolderTreeResponse>>
{
    private readonly IUnitOfWork _unitOfWork;

    public ListFoldersQueryHandler(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<FolderTreeResponse>> Handle(ListFoldersQuery query, CancellationToken cancellationToken)
    {
        var folders = await _unitOfWork.FolderRepository.ListAllAsync(cancellationToken);
        var counts = await _unitOfWork.AutomationRepository.CountByFolderAsync(cancellationToken);

        var byParent = folders.ToLookup(f => f.ParentId);
        FolderNodeResponse Build(ExtendFile.Noctua.Domain.Modules.Organization.Aggregates.Folder folder)
        {
            var children = byParent[folder.Id].OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Select(Build).ToList();
            var own = counts.ByFolder.GetValueOrDefault(folder.Id);
            return new FolderNodeResponse(
                folder.Id, folder.Name, folder.ParentId, folder.Path, folder.Depth, own, own + children.Sum(c => c.TotalAutomationCount), children);
        }

        var roots = byParent[null].OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).Select(Build).ToList();
        return new FolderTreeResponse(roots, counts.Unfiled, counts.Unfiled + counts.ByFolder.Values.Sum());
    }
}
