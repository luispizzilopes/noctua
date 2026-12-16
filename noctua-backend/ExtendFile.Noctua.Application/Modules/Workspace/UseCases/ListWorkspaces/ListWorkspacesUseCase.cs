using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Workspace.UseCases.ListWorkspaces;

public class ListWorkspacesUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPathResolver _pathResolver;

    public ListWorkspacesUseCase(IUnitOfWork unitOfWork, IPathResolver pathResolver)
    {
        _unitOfWork = unitOfWork;
        _pathResolver = pathResolver;
    }

    public async Task<ErrorOr<PaginedResult<WorkspaceResponse>>> ExecuteAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var page = await _unitOfWork.WorkspaceRepository.ListAsync(pagination, cancellationToken);

        return new PaginedResult<WorkspaceResponse>
        {
            Items = page.Items.Select(w => WorkspaceResponse.From(w, _pathResolver.IsAccessible(w.Path))).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
