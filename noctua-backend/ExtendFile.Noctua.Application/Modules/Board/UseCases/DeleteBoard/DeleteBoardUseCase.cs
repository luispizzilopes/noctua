using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.DeleteBoard;

public class DeleteBoardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDestinationUsageChecker _usageChecker;

    public DeleteBoardUseCase(IUnitOfWork unitOfWork, IDestinationUsageChecker usageChecker)
    {
        _unitOfWork = unitOfWork;
        _usageChecker = usageChecker;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(id, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;

        var automations = await _usageChecker.GetActiveAutomationNamesAsync(id, cancellationToken);
        if (automations.Count > 0)
            return BoardErrors.InUse(automations);

        // Os cartões saem junto, por cascata no banco.
        _unitOfWork.BoardRepository.Remove(board);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
