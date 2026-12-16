using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.ListCards;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.ListCards;

public class ListCardsQueryHandler : IRequestHandler<ListCardsQuery, ErrorOr<PaginedResult<CardResponse>>>
{
    private readonly ListCardsUseCase _useCase;

    public ListCardsQueryHandler(ListCardsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<CardResponse>>> Handle(ListCardsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.BoardId, query.ColumnId, query.IncludeArchived, query.Pagination, cancellationToken);
}
