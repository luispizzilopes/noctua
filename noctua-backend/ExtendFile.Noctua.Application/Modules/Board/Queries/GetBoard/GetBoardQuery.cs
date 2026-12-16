using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.GetBoard;

public record GetBoardQuery(Guid Id) : IRequest<ErrorOr<BoardResponse>>;
