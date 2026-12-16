using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.GetCard;

public record GetCardQuery(Guid BoardId, Guid CardId) : IRequest<ErrorOr<CardResponse>>;
