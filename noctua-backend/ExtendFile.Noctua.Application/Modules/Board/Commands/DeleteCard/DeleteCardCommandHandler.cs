using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.DeleteCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.DeleteCard;

public class DeleteCardCommandHandler : IRequestHandler<DeleteCardCommand, ErrorOr<Deleted>>
{
    private readonly DeleteCardUseCase _useCase;

    public DeleteCardCommandHandler(DeleteCardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteCardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.CardId, cancellationToken);
}
