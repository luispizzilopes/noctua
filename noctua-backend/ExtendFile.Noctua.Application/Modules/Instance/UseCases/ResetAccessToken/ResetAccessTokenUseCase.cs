using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.ResetAccessToken;

public class ResetAccessTokenUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRealtimeNotifier _realtimeNotifier;

    public ResetAccessTokenUseCase(IUnitOfWork unitOfWork, IRealtimeNotifier realtimeNotifier)
    {
        _unitOfWork = unitOfWork;
        _realtimeNotifier = realtimeNotifier;
    }

    /// <returns>Quantos tokens foram apagados. Nenhum outro dado é tocado.</returns>
    public async Task<ErrorOr<int>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var removed = await _unitOfWork.AccessTokenRepository.RemoveAllAsync(cancellationToken);
        if (removed > 0)
        {
            await _unitOfWork.CommitAsync(cancellationToken);
            // Quem estava conectado ao hub com o token apagado não pode continuar recebendo eventos.
            await _realtimeNotifier.DisconnectAllAsync(cancellationToken);
        }

        return removed;
    }
}
