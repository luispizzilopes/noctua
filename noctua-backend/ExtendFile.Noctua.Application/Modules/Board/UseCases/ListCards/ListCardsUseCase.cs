using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.ListCards;

public class ListCardsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListCardsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PaginedResult<CardResponse>>> ExecuteAsync(Guid boardId, Guid? columnId, bool includeArchived, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(boardId, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;
        if (columnId is { } id && board.FindColumn(id) is null)
            return BoardErrors.ColumnNotFound;

        var page = await _unitOfWork.CardRepository.ListAsync(boardId, columnId, includeArchived, pagination, cancellationToken);

        return new PaginedResult<CardResponse>
        {
            Items = page.Items.Select(CardResponse.From).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
