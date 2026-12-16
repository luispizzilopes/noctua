using ErrorOr;
using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstanceHealth;

public class GetInstanceHealthUseCase : IUseCase
{
    private readonly IClock _clock;

    public GetInstanceHealthUseCase(IClock clock)
    {
        _clock = clock;
    }

    public Task<ErrorOr<InstanceHealthResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        ErrorOr<InstanceHealthResponse> response = new InstanceHealthResponse("ok", ApplicationVersion.Current, _clock.UtcNow);
        return Task.FromResult(response);
    }
}
