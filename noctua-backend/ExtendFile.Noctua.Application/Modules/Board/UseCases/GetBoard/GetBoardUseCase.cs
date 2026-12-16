using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Board.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Board.Constants;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Application.Modules.Board.UseCases.GetBoard;

public class GetBoardUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetBoardUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<BoardResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var board = await _unitOfWork.BoardRepository.GetByIdAsync(id, cancellationToken);
        if (board is null)
            return BoardErrors.NotFound;

        return BoardResponse.From(board);
    }
}
