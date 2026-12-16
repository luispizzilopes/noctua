using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.GetBoard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.GetBoard;

public class GetBoardQueryHandler : IRequestHandler<GetBoardQuery, ErrorOr<BoardResponse>>
{
    private readonly GetBoardUseCase _useCase;

    public GetBoardQueryHandler(GetBoardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<BoardResponse>> Handle(GetBoardQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Id, cancellationToken);
}
