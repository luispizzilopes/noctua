using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.RenameBoard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RenameBoard;

public record RenameBoardCommand(Guid Id, RenameBoardRequest Request) : IRequest<ErrorOr<BoardResponse>>;
