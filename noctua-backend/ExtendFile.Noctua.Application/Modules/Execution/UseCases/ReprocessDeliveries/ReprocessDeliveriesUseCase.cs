using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Delivery;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.ReprocessDeliveries;

public class ReprocessDeliveriesUseCase : IUseCase
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly TaskDeliveryService _delivery;
    private readonly ILoggerManager _logger;

    public ReprocessDeliveriesUseCase(IUnitOfWork unitOfWork, IClock clock, TaskDeliveryService delivery, ILoggerManager logger)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _delivery = delivery;
        _logger = logger.ForContext<ReprocessDeliveriesUseCase>();
    }

    /// <returns>Quantas execuções foram reprocessadas.</returns>
    public async Task<ErrorOr<int>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var finished = await _unitOfWork.RunRepository.ListFinishedSinceAsync(_clock.UtcNow - Window, cancellationToken);
        var ids = finished.Select(r => r.Id).ToList();

        var processed = 0;
        foreach (var id in ids)
        {
            try
            {
                await _delivery.SyncAsync(id, new DeliveryTrigger(DeliveryTriggerKind.Finished), cancellationToken);
                processed++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Falha ao reprocessar a entrega da execução {Run}.", id);
            }
        }

        return processed;
    }
}
