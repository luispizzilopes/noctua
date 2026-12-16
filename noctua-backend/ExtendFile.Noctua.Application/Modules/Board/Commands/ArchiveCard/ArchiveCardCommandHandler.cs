using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.ArchiveCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.ArchiveCard;

public class ArchiveCardCommandHandler : IRequestHandler<ArchiveCardCommand, ErrorOr<CardResponse>>
{
    private readonly ArchiveCardUseCase _useCase;

    public ArchiveCardCommandHandler(ArchiveCardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<CardResponse>> Handle(ArchiveCardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.CardId, cancellationToken);
}
