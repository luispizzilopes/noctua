using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.ResetAccessToken;

public class ResetAccessTokenUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ResetAccessTokenUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    /// <returns>Quantos tokens foram apagados. Nenhum outro dado é tocado.</returns>
    public async Task<ErrorOr<int>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var removed = await _unitOfWork.AccessTokenRepository.RemoveAllAsync(cancellationToken);
        if (removed > 0)
            await _unitOfWork.CommitAsync(cancellationToken);

        return removed;
    }
}
