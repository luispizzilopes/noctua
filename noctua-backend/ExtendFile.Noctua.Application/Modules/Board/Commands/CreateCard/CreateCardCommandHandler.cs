using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.CreateCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.CreateCard;

public class CreateCardCommandHandler : IRequestHandler<CreateCardCommand, ErrorOr<CardResponse>>
{
    private readonly CreateCardUseCase _useCase;

    public CreateCardCommandHandler(CreateCardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<CardResponse>> Handle(CreateCardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.Request, cancellationToken);
}
