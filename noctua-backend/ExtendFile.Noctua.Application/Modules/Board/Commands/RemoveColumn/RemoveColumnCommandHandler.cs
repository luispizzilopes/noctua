using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.RemoveColumn;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RemoveColumn;

public class RemoveColumnCommandHandler : IRequestHandler<RemoveColumnCommand, ErrorOr<BoardResponse>>
{
    private readonly RemoveColumnUseCase _useCase;

    public RemoveColumnCommandHandler(RemoveColumnUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<BoardResponse>> Handle(RemoveColumnCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.ColumnId, command.DestinationColumnId, cancellationToken);
}
