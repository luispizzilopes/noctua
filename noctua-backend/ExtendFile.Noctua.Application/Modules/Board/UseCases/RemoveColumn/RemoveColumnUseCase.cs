using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.RemoveColumn;

public class RemoveColumnUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IColumnUsageChecker _usageChecker;
    private readonly IClock _clock;

    public RemoveColumnUseCase(IUnitOfWork unitOfWork, IColumnUsageChecker usageChecker, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _usageChecker = usageChecker;
        _clock = clock;
    }

    public async Task<ErrorOr<BoardResponse>> ExecuteAsync(Guid boardId, Guid columnId, Guid? destinationColumnId, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(boardId, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;
        if (board.FindColumn(columnId) is null)
            return BoardErrors.ColumnNotFound;

        var automations = await _usageChecker.GetActiveAutomationNamesAsync(boardId, columnId, cancellationToken);
        if (automations.Count > 0)
            return BoardErrors.ColumnInUse(automations);

        var hasCards = await _unitOfWork.CardRepository.AnyInColumnAsync(columnId, cancellationToken);
        var now = _clock.UtcNow;
        var removed = board.RemoveColumn(columnId, destinationColumnId, hasCards, now);
        if (removed.IsError)
            return removed.Errors;

        // Os cartões vão para o fim da coluna de destino na mesma transação (inclusive os arquivados), sem contar
        // como movimento do usuário (RN-K09).
        if (hasCards && destinationColumnId is { } destinationId)
        {
            var destinationPositions = await _unitOfWork.CardRepository.GetPositionsAsync(destinationId, null, cancellationToken);
            var next = FractionalPosition.Bottom(destinationPositions);
            foreach (var card in await _unitOfWork.CardRepository.GetAllInColumnAsync(columnId, cancellationToken))
            {
                card.RelocateAfterColumnRemoval(destinationId, next, now);
                next += FractionalPosition.Step;
            }
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        return BoardResponse.From(board);
    }
}
