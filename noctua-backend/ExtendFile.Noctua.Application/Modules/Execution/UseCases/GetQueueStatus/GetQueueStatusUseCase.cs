using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetQueueStatus;

public class GetQueueStatusUseCase : IUseCase
{
    private readonly QueueStatusProvider _provider;

    public GetQueueStatusUseCase(QueueStatusProvider provider)
    {
        _provider = provider;
    }

    public async Task<ErrorOr<QueueStatusResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
        => await _provider.GetAsync(cancellationToken);
}
