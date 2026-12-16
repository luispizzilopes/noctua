using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.ListBoards;

public record ListBoardsQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<BoardResponse>>>;
