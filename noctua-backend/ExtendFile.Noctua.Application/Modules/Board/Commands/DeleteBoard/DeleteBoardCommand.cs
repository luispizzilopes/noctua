using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.DeleteBoard;

public record DeleteBoardCommand(Guid Id) : IRequest<ErrorOr<Deleted>>;
