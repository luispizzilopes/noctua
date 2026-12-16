using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.CreateCard;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;
using ExtendFile.Noctua.Domain.Modules.Board.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.CreateCard;

public class CreateCardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public CreateCardUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<CardResponse>> ExecuteAsync(Guid boardId, CreateCardRequest request, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(boardId, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;

        var placement = CardPlacementPolicy.EnsureColumnBelongsToBoard(board, request.ColumnId);
        if (placement.IsError)
            return placement.Errors;

        var content = TaskContent.CreateManual(request.Title, request.Summary, request.Labels, request.Date, request.Artifacts);
        if (content.IsError)
            return content.Errors;

        // Cartão novo entra no topo da coluna.
        var positions = await _unitOfWork.CardRepository.GetPositionsAsync(request.ColumnId, null, cancellationToken);
        var card = CardAggregate.Create(boardId, request.ColumnId, content.Value, FractionalPosition.Top(positions), _clock.UtcNow);

        await _unitOfWork.CardRepository.AddAsync(card, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return CardResponse.From(card);
    }
}
