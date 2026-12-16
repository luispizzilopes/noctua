using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.RenameColumn;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RenameColumn;

public record RenameColumnCommand(Guid BoardId, Guid ColumnId, RenameColumnRequest Request) : IRequest<ErrorOr<BoardResponse>>;
