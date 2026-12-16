using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.RenameColumn;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RenameColumn;

public class RenameColumnCommandHandler : IRequestHandler<RenameColumnCommand, ErrorOr<BoardResponse>>
{
    private readonly RenameColumnUseCase _useCase;

    public RenameColumnCommandHandler(RenameColumnUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<BoardResponse>> Handle(RenameColumnCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.ColumnId, command.Request, cancellationToken);
}
