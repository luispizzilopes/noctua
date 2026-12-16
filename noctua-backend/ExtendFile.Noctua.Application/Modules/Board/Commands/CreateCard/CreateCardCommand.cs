using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.CreateCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.CreateCard;

public record CreateCardCommand(Guid BoardId, CreateCardRequest Request) : IRequest<ErrorOr<CardResponse>>;
