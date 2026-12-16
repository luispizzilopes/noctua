using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.AddColumn;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.AddColumn;

public record AddColumnCommand(Guid BoardId, AddColumnRequest Request) : IRequest<ErrorOr<BoardResponse>>;
