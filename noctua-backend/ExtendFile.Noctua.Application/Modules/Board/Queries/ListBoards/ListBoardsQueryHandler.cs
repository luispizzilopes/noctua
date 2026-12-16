using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.ListBoards;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.ListBoards;

public class ListBoardsQueryHandler : IRequestHandler<ListBoardsQuery, ErrorOr<PaginedResult<BoardResponse>>>
{
    private readonly ListBoardsUseCase _useCase;

    public ListBoardsQueryHandler(ListBoardsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<BoardResponse>>> Handle(ListBoardsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Pagination, cancellationToken);
}
