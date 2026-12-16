using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.RenameBoard;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.RenameBoard;

public class RenameBoardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RenameBoardUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<BoardResponse>> ExecuteAsync(Guid id, RenameBoardRequest request, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(id, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;

        var renamed = board.Rename(request.Name, _clock.UtcNow);
        if (renamed.IsError)
            return renamed.Errors;

        if (await _unitOfWork.BoardRepository.ExistsByNameAsync(board.Name, id, cancellationToken))
            return BoardErrors.NameInUse;

        await _unitOfWork.CommitAsync(cancellationToken);

        return BoardResponse.From(board);
    }
}
