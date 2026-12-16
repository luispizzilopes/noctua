using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.ReorderColumns;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.ReorderColumns;

public class ReorderColumnsCommandHandler : IRequestHandler<ReorderColumnsCommand, ErrorOr<BoardResponse>>
{
    private readonly ReorderColumnsUseCase _useCase;

    public ReorderColumnsCommandHandler(ReorderColumnsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<BoardResponse>> Handle(ReorderColumnsCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.Request, cancellationToken);
}
