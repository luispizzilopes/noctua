using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.MoveCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.MoveCard;

public class MoveCardCommandHandler : IRequestHandler<MoveCardCommand, ErrorOr<CardResponse>>
{
    private readonly MoveCardUseCase _useCase;

    public MoveCardCommandHandler(MoveCardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<CardResponse>> Handle(MoveCardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.CardId, command.Request, cancellationToken);
}
