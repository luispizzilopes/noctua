using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.ReorderColumns;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.ReorderColumns;

public record ReorderColumnsCommand(Guid BoardId, ReorderColumnsRequest Request) : IRequest<ErrorOr<BoardResponse>>;
