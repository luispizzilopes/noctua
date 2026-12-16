using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.RenameBoard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RenameBoard;

public class RenameBoardCommandHandler : IRequestHandler<RenameBoardCommand, ErrorOr<BoardResponse>>
{
    private readonly RenameBoardUseCase _useCase;

    public RenameBoardCommandHandler(RenameBoardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<BoardResponse>> Handle(RenameBoardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, command.Request, cancellationToken);
}
