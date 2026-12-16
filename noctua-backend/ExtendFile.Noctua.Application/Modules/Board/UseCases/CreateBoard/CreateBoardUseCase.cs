using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Application.Modules.Board.Requests.CreateBoard;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.CreateBoard;

public class CreateBoardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public CreateBoardUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<BoardResponse>> ExecuteAsync(CreateBoardRequest request, CancellationToken cancellationToken = default)
    {
        var board = BoardAggregate.Create(request.Name, request.Columns, _clock.UtcNow);
        if (board.IsError)
            return board.Errors;

        if (await _unitOfWork.BoardRepository.ExistsByNameAsync(board.Value.Name, null, cancellationToken))
            return BoardErrors.NameInUse;

        await _unitOfWork.BoardRepository.AddAsync(board.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return BoardResponse.From(board.Value);
    }
}
