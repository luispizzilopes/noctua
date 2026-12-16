using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.AddColumn;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.AddColumn;

public class AddColumnCommandHandler : IRequestHandler<AddColumnCommand, ErrorOr<BoardResponse>>
{
    private readonly AddColumnUseCase _useCase;

    public AddColumnCommandHandler(AddColumnUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<BoardResponse>> Handle(AddColumnCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.BoardId, command.Request, cancellationToken);
}
