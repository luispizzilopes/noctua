using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.RecoverInterruptedRuns;

/// <summary>
/// Recuperação ao iniciar (RN-L08): a etapa em curso das execuções Em andamento vira falha temporária "interrompida"
/// (nova tentativa se ainda houver) e a fila em memória é reconstruída do banco. Em espera e Aguardando aprovação seguem como estão.
/// </summary>
public class RecoverInterruptedRunsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IRunQueue _queue;
    private readonly RunDefinitionLoader _loader;

    public RecoverInterruptedRunsUseCase(IUnitOfWork unitOfWork, IClock clock, IRunQueue queue, RunDefinitionLoader loader)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _queue = queue;
        _loader = loader;
    }

    /// <returns>Quantas execuções estavam interrompidas.</returns>
    public async Task<ErrorOr<int>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        var running = await _unitOfWork.RunRepository.ListByStateAsync(RunState.Running, cancellationToken);
        foreach (var run in running)
            run.MarkInterrupted(await HasAttemptsLeftAsync(run, settings.Limits.MaxRetries, cancellationToken), now);

        if (running.Count > 0)
            await _unitOfWork.CommitAsync(cancellationToken);

        // As que acabaram de voltar à fila já entraram pelo evento; as que estavam na fila antes do reinício entram aqui.
        foreach (var run in await _unitOfWork.RunRepository.ListByStateAsync(RunState.Queued, cancellationToken))
            _queue.Enqueue(new QueuedRun(run.Id, run.AutomationId, run.Priority, run.ScheduledAtUtc, run.CreatedAtUtc, run.NextWorkspaceId));

        return running.Count;
    }

    private async Task<bool> HasAttemptsLeftAsync(Run run, int defaultMaxRetries, CancellationToken cancellationToken)
    {
        var step = run.LastStepRun;
        if (step is null)
            return true;

        var maxRetries = defaultMaxRetries;
        var definition = await _loader.LoadAsync(run, cancellationToken);
        var document = definition.IsError ? null : ExtendFile.Noctua.Domain.Modules.Execution.Services.RunFlow.FindStep(definition.Value, step.StepKey);
        if (document is { MaxRetries: { } own })
            maxRetries = own;

        // Reinício no meio da requisição inicial do polling: o servidor pode tê-la recebido. POST e PATCH sem idempotência
        // falham em vez de reenviar (ADR-13, decisão 7).
        if (document is { ActionType: ExtendFile.Noctua.Domain.Modules.Automation.Enums.ActionType.HttpPolling, Polling.Initial: { IsUnsafeToRepeat: true, RetryNonIdempotent: false } }
            && step.Poll is null)
            return false;

        // Reinício no meio da requisição inicial do callback: o servidor pode tê-la recebido e, aceita ou não, o token já existe. POST e PATCH
        // sem idempotência falham em vez de reenviar; a que já foi aceita nunca reenvia (RN-H31, RN-H39).
        if (document is { ActionType: ExtendFile.Noctua.Domain.Modules.Automation.Enums.ActionType.HttpCallback, Callback.Request: { IsUnsafeToRepeat: true, RetryNonIdempotent: false } }
            && run.CallbackWaitOf(step.Id)?.Accepted != true)
            return false;

        return run.AttemptsFor(step.StepKey, step.ItemIndex) <= maxRetries;
    }
}
