using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.UpdateCard;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.UpdateCard;

public class UpdateCardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public UpdateCardUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<CardResponse>> ExecuteAsync(Guid boardId, Guid cardId, UpdateCardRequest request, CancellationToken cancellationToken = default)
    {
        var card = await _unitOfWork.CardRepository.GetByIdAsync(boardId, cardId, cancellationToken);
        if (card is null)
            return CardErrors.NotFound;

        var content = card.Content.Edit(request.Title, request.Summary, request.Labels, request.Date, request.Artifacts);
        if (content.IsError)
            return content.Errors;

        var updated = card.UpdateContent(content.Value, _clock.UtcNow);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        return CardResponse.From(card);
    }
}
