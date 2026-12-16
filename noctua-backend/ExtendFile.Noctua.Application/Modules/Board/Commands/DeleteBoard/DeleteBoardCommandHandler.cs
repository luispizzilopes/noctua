using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.DeleteBoard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.DeleteBoard;

public class DeleteBoardCommandHandler : IRequestHandler<DeleteBoardCommand, ErrorOr<Deleted>>
{
    private readonly DeleteBoardUseCase _useCase;

    public DeleteBoardCommandHandler(DeleteBoardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteBoardCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
