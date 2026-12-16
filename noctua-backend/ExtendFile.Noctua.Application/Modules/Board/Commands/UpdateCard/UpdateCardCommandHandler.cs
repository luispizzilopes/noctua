using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.UpdateCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.UpdateCard;

public class UpdateCardCommandHandler : IRequestHandler<UpdateCardCommand, ErrorOr<CardResponse>>
{
    private readonly UpdateCardUseCase _useCase;

    public UpdateCardCommandHandler(UpdateCardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<CardResponse>> Handle(UpdateCardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.CardId, command.Request, cancellationToken);
}
