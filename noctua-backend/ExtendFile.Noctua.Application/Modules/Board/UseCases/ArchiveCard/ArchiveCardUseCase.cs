using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.ArchiveCard;

public class ArchiveCardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ArchiveCardUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<CardResponse>> ExecuteAsync(Guid boardId, Guid cardId, CancellationToken cancellationToken = default)
    {
        var card = await _unitOfWork.CardRepository.GetByIdAsync(boardId, cardId, cancellationToken);
        if (card is null)
            return CardErrors.NotFound;

        card.Archive(_clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);

        return CardResponse.From(card);
    }
}
