using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.UseCases.GetCard;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Board.Queries.GetCard;

public class GetCardQueryHandler : IRequestHandler<GetCardQuery, ErrorOr<CardResponse>>
{
    private readonly GetCardUseCase _useCase;

    public GetCardQueryHandler(GetCardUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<CardResponse>> Handle(GetCardQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.BoardId, query.CardId, cancellationToken);
}
