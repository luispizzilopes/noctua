using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.ListCards;

public record ListCardsQuery(Guid BoardId, Guid? ColumnId, bool IncludeArchived, PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<CardResponse>>>;
