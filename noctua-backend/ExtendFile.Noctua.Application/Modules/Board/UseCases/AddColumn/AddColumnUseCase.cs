using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.AddColumn;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.AddColumn;

public class AddColumnUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public AddColumnUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<BoardResponse>> ExecuteAsync(Guid boardId, AddColumnRequest request, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(boardId, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;

        var added = board.AddColumn(request.Name, _clock.UtcNow);
        if (added.IsError)
            return added.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        return BoardResponse.From(board);
    }
}
