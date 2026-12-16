using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.DeleteCard;

public class DeleteCardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public DeleteCardUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(Guid boardId, Guid cardId, CancellationToken cancellationToken = default)
    {
        var card = await _unitOfWork.CardRepository.GetByIdAsync(boardId, cardId, cancellationToken);
        if (card is null)
            return CardErrors.NotFound;

        card.MarkDeleted();
        _unitOfWork.CardRepository.Remove(card);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
