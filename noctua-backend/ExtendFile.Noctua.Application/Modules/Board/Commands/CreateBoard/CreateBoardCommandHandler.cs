using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.CreateBoard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.CreateBoard;

public class CreateBoardCommandHandler : IRequestHandler<CreateBoardCommand, ErrorOr<BoardResponse>>
{
    private readonly CreateBoardUseCase _useCase;

    public CreateBoardCommandHandler(CreateBoardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<BoardResponse>> Handle(CreateBoardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
