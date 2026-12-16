using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.DeleteCard;

public record DeleteCardCommand(Guid BoardId, Guid CardId) : IRequest<ErrorOr<Deleted>>;
