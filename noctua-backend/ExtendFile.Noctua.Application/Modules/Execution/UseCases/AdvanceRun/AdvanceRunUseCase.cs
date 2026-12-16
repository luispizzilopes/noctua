using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.AdvanceRun;

/// <summary>
/// Executa <b>um</b> passo da execução (ADR-06): abre a passagem pela etapa (commit curto), roda a etapa pelo
/// <see cref="IStepExecutor"/> sem nenhuma alteração pendente e então grava o resultado e o próximo passo. As duas gravações
/// são separadas de propósito: uma colisão de versão na segunda (ex.: cancelamento pelo usuário) repete só a gravação,
/// nunca a etapa, que pode ter durado horas.
/// </summary>
public class AdvanceRunUseCase : IUseCase
{
    private const int MaxFinalizeAttempts = 5;

    private sealed record StartedStep(
        Guid StepRunId, AutomationDocument Definition, StepDocument Step, StepExecutionRequest Request, int MaxRetries);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly RunDefinitionLoader _loader;
    private readonly IStepExecutor _executor;
    private readonly INextStepResolver _resolver;
    private readonly IRunCancellationRegistry _registry;
    private readonly IRunQueue _queue;
    private readonly ILoggerManager _logger;

    public AdvanceRunUseCase(
        IUnitOfWork unitOfWork, IClock clock, RunDefinitionLoader loader, IStepExecutor executor, INextStepResolver resolver,
        IRunCancellationRegistry registry, IRunQueue queue, ILoggerManager logger)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _loader = loader;
        _executor = executor;
        _resolver = resolver;
        _registry = registry;
        _queue = queue;
        _logger = logger.ForContext<AdvanceRunUseCase>();
    }

    public async Task<ErrorOr<Success>> ExecuteAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var started = await StartAsync(runId, cancellationToken);
        if (started.IsError)
            return started.Errors;
        if (started.Value is null)
            return Result.Success;

        var step = started.Value;
        var outcome = await RunStepAsync(runId, step.Request, cancellationToken);

        // O processo está encerrando: a execução fica Em andamento e a recuperação ao iniciar a trata como interrompida.
        if (cancellationToken.IsCancellationRequested)
            return Result.Success;

        var pauseUntil = await FinalizeAsync(runId, step, outcome, cancellationToken);
        if (pauseUntil is { } until)
            _queue.PauseUntil(until);

        return Result.Success;
    }

    // ---------- 1. abrir a passagem pela etapa

    private async Task<ErrorOr<StartedStep?>> StartAsync(Guid runId, CancellationToken cancellationToken)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);

        // Cancelada, pulada ou já avançada enquanto esperava na fila: não há nada a fazer.
        if (run is null || run.State != RunState.Queued)
            return (StartedStep?)null;

        var now = _clock.UtcNow;

        var definition = await _loader.LoadAsync(run, cancellationToken);
        if (definition.IsError)
            return await FailAsync(run, definition.FirstError.Description, cancellationToken);

        var step = run.NextStepKey is { } key ? RunFlow.FindStep(definition.Value, key) : null;
        if (step is null)
            return await FailAsync(run, RunErrors.StepMissing(run.NextStepKey ?? "?").Description, cancellationToken);

        var started = run.Start(now);
        if (started.IsError)
            return started.Errors;

        var stepRun = run.BeginStep(step.Id ?? Guid.Empty, step.Key, null, now);
        if (stepRun.IsError)
            return stepRun.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var request = new StepExecutionRequest(
            run.Id, run.AutomationId, run.AutomationName, definition.Value, step, null, stepRun.Value.Attempt,
            EffectiveVariables(definition.Value, run), PreviousOutputs(run), run.IsTest, StepRunId: stepRun.Value.Id);

        return new StartedStep(stepRun.Value.Id, definition.Value, step, request, step.MaxRetries ?? settings.Limits.MaxRetries);
    }

    private async Task<ErrorOr<StartedStep?>> FailAsync(Run run, string reason, CancellationToken cancellationToken)
    {
        run.Finish(RunState.Failed, reason, _clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);
        return (StartedStep?)null;
    }

    private static IReadOnlyDictionary<string, string> EffectiveVariables(AutomationDocument definition, Run run)
    {
        var values = (definition.Variables ?? []).Where(v => v.DefaultValue is not null).ToDictionary(v => v.Name, v => v.DefaultValue!);
        foreach (var (name, value) in run.Variables)
            values[name] = value;
        return values;
    }

    private static IReadOnlyDictionary<string, StepOutput> PreviousOutputs(Run run)
        => run.StepRuns.Where(s => s.Output is not null && s.State is StepRunState.Succeeded or StepRunState.NothingFound or StepRunState.Reused)
            .OrderBy(s => s.StartedAtUtc).GroupBy(s => s.StepKey).ToDictionary(g => g.Key, g => g.Last().Output!);

    // ---------- 2. rodar a etapa

    private async Task<StepOutcome> RunStepAsync(Guid runId, StepExecutionRequest request, CancellationToken cancellationToken)
    {
        var token = _registry.Register(runId, cancellationToken);
        try
        {
            return await _executor.ExecuteAsync(request, token);
        }
        catch (OperationCanceledException)
        {
            return StepOutcome.Cancelled();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Falha inesperada ao executar a etapa {Step} da execução {Run}.", request.Step.Key, runId);
            return StepOutcome.Failed(new StepFailure(FailureKind.Temporary, "Falha inesperada ao executar a etapa."));
        }
        finally
        {
            _registry.Unregister(runId);
        }
    }

    // ---------- 3. gravar o resultado e decidir o próximo passo

    /// <returns>Se o limite de uso foi atingido, até quando pausar a fila.</returns>
    private async Task<DateTime?> FinalizeAsync(Guid runId, StartedStep step, StepOutcome outcome, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
            if (run is null || run.State != RunState.Running)
                return null;

            Apply(run, step, outcome);

            try
            {
                await _unitOfWork.CommitAsync(cancellationToken);
                return outcome.Failure is { Kind: FailureKind.UsageLimit, RetryAfterUtc: { } until } ? until : null;
            }
            catch (ConcurrencyConflictException) when (attempt < MaxFinalizeAttempts)
            {
                // Alguém alterou a execução enquanto a etapa rodava; o UnitOfWork já descartou o estado rastreado.
            }
        }
    }

    private void Apply(Run run, StartedStep step, StepOutcome outcome)
    {
        var now = _clock.UtcNow;

        if (outcome.Kind == StepOutcomeKind.Cancelled || run.CancellationRequested)
        {
            run.AddPartialChanges(outcome.PartialChanges ?? []);
            run.Cancel(run.CancellationReason ?? "cancelada pelo usuário", now, outcome.Details);
            return;
        }

        if (outcome.Kind == StepOutcomeKind.Failed)
        {
            ApplyFailure(run, step, outcome, now);
            return;
        }

        var state = outcome.Kind == StepOutcomeKind.NothingFound ? StepRunState.NothingFound : StepRunState.Succeeded;
        run.CompleteStep(step.StepRunId, state, outcome.Output, null, now, outcome.Details);
        Follow(run, step.Definition, now);
    }

    private void ApplyFailure(Run run, StartedStep step, StepOutcome outcome, DateTime now)
    {
        var failure = outcome.Failure!;
        run.CompleteStep(step.StepRunId, StepRunState.Failed, null, failure, now, outcome.Details);
        run.AddPartialChanges(outcome.PartialChanges ?? []);

        // Limite de uso não gasta tentativa: a fila toda espera e a etapa roda de novo (RN-L04).
        var attempts = run.AttemptsFor(step.Step.Key, null);
        var retryLimit = Math.Min(step.MaxRetries, failure.RetryLimit ?? step.MaxRetries);
        var canRetry = failure.Kind == FailureKind.UsageLimit || (failure.CanRetry && attempts <= retryLimit);
        if (canRetry)
        {
            run.SetNextStep(step.Step.Key, RunFlow.WritableWorkspace(step.Step));

            // Falha temporária espera mais a cada tentativa (1, 2, 4, 8… até 30 min, RN-E06); o limite de uso já pausa a fila.
            if (failure.Kind == FailureKind.UsageLimit)
                run.Queue(now);
            else
                run.WaitUntil(now + RunBackoff.After(attempts), now);
            return;
        }

        if (step.Step.Optional)
        {
            run.RecordOptionalFailure();
            Follow(run, step.Definition, now);
            return;
        }

        run.Finish(RunState.Failed, failure.Message, now);
    }

    private void Follow(Run run, AutomationDocument definition, DateTime now)
    {
        var next = _resolver.Resolve(definition, run);

        switch (next.Kind)
        {
            case NextActionKind.RunStep:
                if (!MoveTo(run, definition, next.StepKey!, now))
                    return;
                run.Queue(now);
                break;

            case NextActionKind.Wait:
                if (!MoveTo(run, definition, next.StepKey!, now))
                    return;
                run.WaitUntil(next.ResumeAtUtc!.Value, now);
                break;

            case NextActionKind.RequestApproval:
                if (!MoveTo(run, definition, next.StepKey!, now))
                    return;
                run.RequestApproval(now);
                break;

            default:
                run.Finish(next.FinalState!.Value, next.Reason, now);
                break;
        }
    }

    private static bool MoveTo(Run run, AutomationDocument definition, string stepKey, DateTime now)
    {
        if (RunFlow.FindStep(definition, stepKey) is not { } step)
        {
            run.Finish(RunState.Failed, RunErrors.StepMissing(stepKey).Description, now);
            return false;
        }

        run.SetNextStep(step.Key, RunFlow.WritableWorkspace(step));
        return true;
    }
}
