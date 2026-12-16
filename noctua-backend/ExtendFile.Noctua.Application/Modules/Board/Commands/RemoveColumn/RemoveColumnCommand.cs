using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RemoveColumn;

public record RemoveColumnCommand(Guid BoardId, Guid ColumnId, Guid? DestinationColumnId) : IRequest<ErrorOr<BoardResponse>>;
