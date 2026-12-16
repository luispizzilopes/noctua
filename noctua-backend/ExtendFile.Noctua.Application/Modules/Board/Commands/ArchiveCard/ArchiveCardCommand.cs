using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.ArchiveCard;

public record ArchiveCardCommand(Guid BoardId, Guid CardId) : IRequest<ErrorOr<CardResponse>>;
