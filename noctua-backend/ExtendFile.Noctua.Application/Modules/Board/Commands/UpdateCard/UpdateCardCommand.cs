using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.UpdateCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.UpdateCard;

public record UpdateCardCommand(Guid BoardId, Guid CardId, UpdateCardRequest Request) : IRequest<ErrorOr<CardResponse>>;
