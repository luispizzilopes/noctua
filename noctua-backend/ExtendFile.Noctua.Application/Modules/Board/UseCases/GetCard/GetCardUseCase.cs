using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.GetCard;

public class GetCardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetCardUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<CardResponse>> ExecuteAsync(Guid boardId, Guid cardId, CancellationToken cancellationToken = default)
    {
        var card = await _unitOfWork.CardRepository.GetByIdAsync(boardId, cardId, cancellationToken);
        if (card is null)
            return CardErrors.NotFound;

        return CardResponse.From(card);
    }
}
