using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.RenameColumn;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.RenameColumn;

public class RenameColumnUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RenameColumnUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<BoardResponse>> ExecuteAsync(Guid boardId, Guid columnId, RenameColumnRequest request, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(boardId, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;

        var renamed = board.RenameColumn(columnId, request.Name, _clock.UtcNow);
        if (renamed.IsError)
            return renamed.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        return BoardResponse.From(board);
    }
}
