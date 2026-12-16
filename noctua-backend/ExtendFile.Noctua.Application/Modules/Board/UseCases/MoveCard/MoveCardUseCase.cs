using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.MoveCard;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;
using ExtendFile.Noctua.Domain.Modules.Board.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.MoveCard;

public class MoveCardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public MoveCardUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<CardResponse>> ExecuteAsync(Guid boardId, Guid cardId, MoveCardRequest request, CancellationToken cancellationToken = default)
    {
        var card = await _unitOfWork.CardRepository.GetByIdAsync(boardId, cardId, cancellationToken);
        if (card is null)
            return CardErrors.NotFound;

        var board = await _unitOfWork.BoardRepository.GetByIdAsync(boardId, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;

        var placement = CardPlacementPolicy.EnsureColumnBelongsToBoard(board, request.ColumnId);
        if (placement.IsError)
            return placement.Errors;

        var now = _clock.UtcNow;
        var positions = await _unitOfWork.CardRepository.GetPositionsAsync(request.ColumnId, cardId, cancellationToken);
        var (position, needsRenormalization) = FractionalPosition.At(positions, request.Index);

        if (needsRenormalization)
        {
            // Acabou o espaço entre os vizinhos: renumera a coluna inteira, deixando o cartão no índice pedido.
            var others = await _unitOfWork.CardRepository.GetActiveInColumnAsync(request.ColumnId, cardId, cancellationToken);
            var index = Math.Clamp(request.Index, 0, others.Count);
            for (var i = 0; i < others.Count; i++)
                others[i].Reposition(FractionalPosition.Renormalized(i < index ? i : i + 1));
            position = FractionalPosition.Renormalized(index);
        }

        var moved = card.MoveByUser(request.ColumnId, position, now);
        if (moved.IsError)
            return moved.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        return CardResponse.From(card);
    }
}
