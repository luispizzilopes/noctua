using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.ListBoards;

public class ListBoardsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListBoardsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PaginedResult<BoardResponse>>> ExecuteAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var page = await _unitOfWork.BoardRepository.ListAsync(pagination, cancellationToken);

        return new PaginedResult<BoardResponse>
        {
            Items = page.Items.Select(BoardResponse.From).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
