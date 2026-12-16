using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.CreateBoard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.CreateBoard;

public record CreateBoardCommand(CreateBoardRequest Request) : IRequest<ErrorOr<BoardResponse>>;
