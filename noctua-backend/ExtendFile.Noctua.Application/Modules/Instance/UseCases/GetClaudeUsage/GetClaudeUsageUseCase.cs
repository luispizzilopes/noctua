using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetClaudeUsage;

/// <summary>O último estado dos limites do plano; nada é consultado ao Claude aqui (não gasta uso).</summary>
public class GetClaudeUsageUseCase : IUseCase
{
    private readonly IClaudeUsageStore _store;
    private readonly IClock _clock;

    public GetClaudeUsageUseCase(IClaudeUsageStore store, IClock clock)
    {
        _store = store;
        _clock = clock;
    }

    public Task<ErrorOr<ClaudeUsageResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = _store.Latest;
        if (snapshot is null)
            return Task.FromResult<ErrorOr<ClaudeUsageResponse>>(new ClaudeUsageResponse(null, null, null));

        return Task.FromResult<ErrorOr<ClaudeUsageResponse>>(
            new ClaudeUsageResponse(Map(snapshot.FiveHour), Map(snapshot.SevenDay), snapshot.CapturedAtUtc));
    }

    // Janela que já reiniciou desde a leitura: o consumo dela voltou a zero.
    private UsageWindowResponse? Map(ClaudeUsageWindow? window)
    {
        if (window is null)
            return null;

        var expired = window.ResetsAtUtc <= _clock.UtcNow;
        return new UsageWindowResponse(expired ? 0 : window.Utilization, window.ResetsAtUtc, expired);
    }
}
