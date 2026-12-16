using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.MoveCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.MoveCard;

public record MoveCardCommand(Guid BoardId, Guid CardId, MoveCardRequest Request) : IRequest<ErrorOr<CardResponse>>;
