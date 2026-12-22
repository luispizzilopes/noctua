using System.Text.Json;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Conditions;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.AdvanceRun;

/// <summary>
/// Executa <b>um</b> passo da execução (ADR-06): abre a passagem pela etapa (commit curto), roda a etapa pelo
/// <see cref="IStepExecutor"/> sem nenhuma alteração pendente, avalia as condições das saídas e então grava o resultado e o
/// próximo passo. As duas gravações são separadas de propósito: uma colisão de versão na segunda (ex.: cancelamento pelo
/// usuário) repete só a gravação, nunca a etapa nem as perguntas ao Claude, que podem ter custado horas e uso.
/// </summary>
public class AdvanceRunUseCase : IUseCase
{
    private const int MaxFinalizeAttempts = 5;

    private sealed record Limits(int MaxRetries, int MaxItems, int ApprovalDeadlineHours);

    private sealed record StartedStep(
        Guid StepRunId, AutomationDocument Definition, StepDocument Step, StepExecutionRequest Request, Limits Limits, TimeZoneInfo Zone);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly RunDefinitionLoader _loader;
    private readonly IStepExecutor _executor;
    private readonly INextStepResolver _resolver;
    private readonly ConditionEvaluationService _conditions;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly IRunCancellationRegistry _registry;
    private readonly IRunQueue _queue;
    private readonly ILoggerManager _logger;
    private readonly ICallbackKeyProvider _callbackKeys;

    public AdvanceRunUseCase(
        IUnitOfWork unitOfWork, IClock clock, RunDefinitionLoader loader, IStepExecutor executor, INextStepResolver resolver,
        ConditionEvaluationService conditions, IInstanceTimeZoneProvider timeZones, IRunCancellationRegistry registry, IRunQueue queue,
        ILoggerManager logger, ICallbackKeyProvider callbackKeys)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _loader = loader;
        _executor = executor;
        _resolver = resolver;
        _conditions = conditions;
        _timeZones = timeZones;
        _registry = registry;
        _queue = queue;
        _logger = logger.ForContext<AdvanceRunUseCase>();
        _callbackKeys = callbackKeys;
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

        var evaluation = await EvaluateAsync(step, outcome, cancellationToken);
        if (evaluation.Usage is { } usage)
            outcome = outcome with { Details = AddUsage(outcome.Details, usage) };

        var pauseUntil = await FinalizeAsync(runId, step, outcome, evaluation, cancellationToken);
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

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        // Uma execução retomada que começa no início de uma repetição ainda não abriu o bloco: os itens vêm das saídas reaproveitadas (RN-E12).
        if (step.Repeat is not null && run.ActiveRepeatStepKey is null && run.ItemRuns.All(i => i.RepeatStepKey != step.Key)
            && !BeginRepeat(run, step, settings.Limits.MaxItemsPerRepeat))
            return await FailAsync(run, "A lista de itens da repetição está vazia, então não há o que repetir.", cancellationToken);

        var started = run.Start(now);
        if (started.IsError)
            return started.Errors;

        var itemIndex = run.NextItemIndex;
        var item = run.CurrentItem?.Value;
        var redo = run.TakePendingRedo(step.Key, itemIndex);

        var stepRun = run.BeginStep(step.Id ?? Guid.Empty, step.Key, itemIndex, now);
        if (stepRun.IsError)
            return stepRun.Errors;

        // Etapa de callback: a espera nasce no mesmo commit que abre a passagem, antes de a requisição inicial sair, para um callback
        // rapidíssimo encontrá-la (RN-H38). As novas tentativas da inicial reaproveitam a espera, e o token (RN-H30).
        CallbackWait? wait = null;
        if (step is { ActionType: ActionType.HttpCallback, Callback: { } callbackStep })
        {
            var callbackKey = _callbackKeys.GetKey();
            var opened = run.OpenCallbackWait(stepRun.Value, id => CallbackToken.Hash(CallbackToken.Derive(callbackKey, id)), callbackStep, now);
            if (opened.IsError)
                return opened.Errors;
            wait = opened.Value;
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        // Retomada: a instrução alternativa vale só na etapa que o usuário escolheu, sem tocar na definição (RN-E13).
        var effectiveStep = run.InstructionOverrideFor(step.Key) is { } instruction ? step with { Instruction = instruction } : step;
        var request = new StepExecutionRequest(
            run.Id, run.AutomationId, run.AutomationName, definition.Value, effectiveStep, itemIndex, stepRun.Value.Attempt,
            EffectiveVariables(definition.Value, run), RunOutputs.Latest(run), run.IsTest, item, stepRun.Value.Id,
            redo is { } r ? new RedoContext(r.Previous, r.Comment) : null, stepRun.Value.Poll, wait?.ToState());

        var limits = new Limits(
            step.MaxRetries ?? settings.Limits.MaxRetries,
            settings.Limits.MaxItemsPerRepeat,
            definition.Value.Settings?.ApprovalDeadlineHours ?? settings.Limits.ApprovalDeadlineHours);

        var zone = RunTimeZone.Of(definition.Value, await _timeZones.GetAsync(cancellationToken));
        return new StartedStep(stepRun.Value.Id, definition.Value, step, request, limits, zone);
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

    // ---------- 3. avaliar as condições das saídas (uma vez, fora da gravação que pode se repetir)

    private async Task<EvaluationBatch> EvaluateAsync(StartedStep step, StepOutcome outcome, CancellationToken cancellationToken)
    {
        if (!(step.Step.Links ?? []).Any(l => l.Condition is { Kind: not ConditionKind.Otherwise }))
            return EvaluationBatch.Empty;

        StatusConditionValue? status = outcome.Kind switch
        {
            StepOutcomeKind.Succeeded => StatusConditionValue.Success,
            StepOutcomeKind.NothingFound => StatusConditionValue.NothingFound,
            // Etapa opcional que falhou de vez segue pelas saídas como se tivesse status "falha" (RN-S10).
            StepOutcomeKind.Failed when IsFinalOptionalFailure(step, outcome.Failure!) => StatusConditionValue.Failure,
            _ => null
        };

        return status is { } value
            ? await _conditions.EvaluateAsync(step.Step, new StepResultView(value, outcome.Output), cancellationToken)
            : EvaluationBatch.Empty;
    }

    private static bool IsFinalOptionalFailure(StartedStep step, StepFailure failure)
        => step.Step.Optional && !WillRetry(failure, step.Request.Attempt, step.Limits.MaxRetries);

    // Limite de uso não gasta tentativa: a fila toda espera e a etapa roda de novo (RN-L04).
    private static bool WillRetry(StepFailure failure, int attempts, int maxRetries)
        => failure.Kind == FailureKind.UsageLimit
           || (failure.CanRetry && attempts <= Math.Min(maxRetries, failure.RetryLimit ?? maxRetries));

    private static StepRunDetails AddUsage(StepRunDetails? details, StepUsage extra)
    {
        details ??= new StepRunDetails();
        var current = details.Usage ?? new StepUsage(0, 0, 0, 0, 0, null);
        return details with
        {
            Usage = new StepUsage(
                current.DurationMs + extra.DurationMs, current.InputTokens + extra.InputTokens, current.OutputTokens + extra.OutputTokens,
                current.CacheReadTokens + extra.CacheReadTokens, current.CacheCreationTokens + extra.CacheCreationTokens, current.CostUsd)
        };
    }

    // ---------- 4. gravar o resultado e decidir o próximo passo

    /// <returns>Se o limite de uso foi atingido, até quando pausar a fila.</returns>
    private async Task<DateTime?> FinalizeAsync(
        Guid runId, StartedStep step, StepOutcome outcome, EvaluationBatch evaluation, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
            if (run is null || run.State != RunState.Running)
                return null;

            Apply(run, step, outcome, evaluation);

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

    private void Apply(Run run, StartedStep step, StepOutcome outcome, EvaluationBatch evaluation)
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
            ApplyFailure(run, step, outcome, evaluation, now);
            return;
        }

        // Etapa de polling: a consulta não decidiu, e a execução espera a próxima sem ocupar vaga (RN-H23).
        if (outcome is { Kind: StepOutcomeKind.Waiting, Poll: { } waiting, NextPollAtUtc: { } nextPoll })
        {
            run.WaitForPoll(step.StepRunId, waiting, nextPoll, now);
            return;
        }

        // Etapa de callback: a requisição inicial foi aceita, e a execução espera a chamada sem ocupar vaga (RN-H32).
        if (outcome.Kind == StepOutcomeKind.WaitingCallback)
        {
            run.WaitForCallback(step.StepRunId, step.Step.Callback?.Deadline ?? TimeSpan.FromMinutes(StepCallback.DefaultDeadlineMinutes), now);
            return;
        }

        if (outcome.Poll is { } polled)
            run.RecordPoll(step.StepRunId, polled, now);

        // Prazo ou máximo de consultas vencido com a ação "expirar": a execução termina Expirada (RN-H21).
        if (outcome.Kind == StepOutcomeKind.Expired)
        {
            run.CompleteStep(step.StepRunId, StepRunState.Failed, null, outcome.Failure, now, outcome.Details);
            run.ExpirePoll(outcome.Failure!.Message, now);
            return;
        }

        var state = outcome.Kind == StepOutcomeKind.NothingFound ? StepRunState.NothingFound : StepRunState.Succeeded;
        run.CompleteStep(step.StepRunId, state, outcome.Output, null, now, outcome.Details);
        run.RecordEvaluations(step.StepRunId, evaluation.Records, now);
        Follow(run, step, now, outcome.Output, failureMessage: null);
    }

    private void ApplyFailure(Run run, StartedStep step, StepOutcome outcome, EvaluationBatch evaluation, DateTime now)
    {
        var failure = outcome.Failure!;
        if (outcome.Poll is { } polled)
            run.RecordPoll(step.StepRunId, polled, now);
        run.CompleteStep(step.StepRunId, StepRunState.Failed, null, failure, now, outcome.Details);
        run.AddPartialChanges(outcome.PartialChanges ?? []);

        var attempts = run.AttemptsFor(step.Step.Key, step.Request.ItemIndex);
        var willRetry = WillRetry(failure, attempts, step.Limits.MaxRetries);

        // Sem nova tentativa, o token deixa de valer e nenhuma espera fica pendente (RN-H31).
        run.CallbackStepFailed(step.StepRunId, willRetry);

        if (willRetry)
        {
            run.SetNextStep(step.Step.Key, RunFlow.WritableWorkspace(step.Step));

            // Falha temporária espera mais a cada tentativa (1, 2, 4, 8… até 30 min, RN-E06); o limite de uso já pausa a fila.
            if (failure.Kind == FailureKind.UsageLimit)
                run.Queue(now);
            else
            {
                // Retry-After do servidor (RN-H07) só alonga a espera; nunca a encurta abaixo da crescente.
                var until = now + RunBackoff.After(attempts);
                run.WaitUntil(failure.RetryAfterUtc is { } requested && requested > until ? requested : until, now);
            }
            return;
        }

        if (step.Step.Optional)
        {
            run.RecordOptionalFailure();
            run.RecordEvaluations(step.StepRunId, evaluation.Records, now);
            Follow(run, step, now, output: null, failureMessage: null);
            return;
        }

        // Em repetição, a falha é do item: os demais seguem (RN-S20). Fora dela, a execução falha.
        if (run.CurrentItem is not null && step.Request.ItemIndex is not null)
        {
            Follow(run, step, now, output: null, failureMessage: failure.Message);
            return;
        }

        run.Finish(RunState.Failed, failure.Message, now);
    }

    /// <summary>Depois de uma passagem concluída: fecha o item/bloco quando for o caso e decide o próximo passo.</summary>
    private void Follow(Run run, StartedStep step, DateTime now, StepOutput? output, string? failureMessage)
    {
        var definition = step.Definition;
        string? fromKey = null;
        Guid? fromRunId = null;
        NextAction? next = null;

        if (run.ActiveRepeatStepKey is { } repeatKey && step.Request.ItemIndex is not null && RunFlow.FindStep(definition, repeatKey) is { } start)
        {
            var endKey = EndOf(start);
            var itemFailed = failureMessage is not null;
            var atEnd = itemFailed || step.Step.Key == endKey;

            if (!atEnd)
            {
                next = _resolver.Resolve(definition, run, Context(step, now));
                // O caminho dentro do bloco acabou antes do fim: o item termina aqui.
                atEnd = next.Kind == NextActionKind.Finish;
            }

            if (atEnd)
            {
                if (itemFailed)
                    run.FailCurrentItem(failureMessage!);
                else
                    run.CompleteCurrentItem(output?.Summary, output?.FieldsJson);

                if (run.AdvanceItem())
                {
                    run.SetNextStep(start.Key, RunFlow.WritableWorkspace(start));
                    run.Queue(now);
                    return;
                }

                // Último item: segue as saídas do fim do bloco, que veem a lista com o resultado de todos (RN-S19).
                fromKey = endKey;
                fromRunId = itemFailed || step.Step.Key != endKey ? Guid.Empty : step.StepRunId;
                next = null;
            }
        }

        next ??= _resolver.Resolve(definition, run, Context(step, now, fromKey, fromRunId));

        // Entrar no início de uma repetição abre o bloco; sem itens, ele é pulado e a decisão sai do fim dele.
        for (var guard = 0; guard < definition.Steps!.Count && next.Kind is NextActionKind.RunStep or NextActionKind.Wait or NextActionKind.RequestApproval; guard++)
        {
            if (RunFlow.FindStep(definition, next.StepKey!) is not { Repeat: not null } target || run.ActiveRepeatStepKey == target.Key)
                break;

            if (BeginRepeat(run, target, step.Limits.MaxItems))
                break;

            next = _resolver.Resolve(definition, run, Context(step, now, EndOf(target), Guid.Empty));
        }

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
                run.RequestApproval(step.StepRunId, next.StepKey!, now.AddHours(step.Limits.ApprovalDeadlineHours), now, next.ApprovalPolicy);
                break;

            default:
                run.Finish(next.FinalState!.Value, next.Reason, now);
                break;
        }
    }

    private static NextStepContext Context(StartedStep step, DateTime now, string? fromKey = null, Guid? stepRunId = null)
        => new(now, step.Zone, fromKey ?? step.Step.Key, stepRunId ?? step.StepRunId);

    private static string EndOf(StepDocument start) => string.IsNullOrWhiteSpace(start.Repeat?.EndStepKey) ? start.Key : start.Repeat!.EndStepKey!;

    /// <summary>Cria os itens a partir do campo de lista da etapa de origem. Devolve se há algum item a processar.</summary>
    private static bool BeginRepeat(Run run, StepDocument start, int defaultMaxItems)
    {
        var repeat = start.Repeat!;
        var values = new List<string>();

        if (RunOutputs.Latest(run).TryGetValue(repeat.SourceStepKey, out var source))
        {
            try
            {
                using var fields = JsonDocument.Parse(string.IsNullOrWhiteSpace(source.FieldsJson) ? "{}" : source.FieldsJson);
                if (fields.RootElement.TryGetProperty(repeat.Field, out var list) && list.ValueKind == JsonValueKind.Array)
                    values.AddRange(list.EnumerateArray().Select(i => i.ValueKind == JsonValueKind.String ? i.GetString() ?? string.Empty : i.GetRawText()));
            }
            catch (JsonException)
            {
                // Campo ilegível: nenhum item.
            }
        }

        run.BeginRepeat(start.Key, values, repeat.MaxItems ?? defaultMaxItems);
        return run.ActiveRepeatStepKey == start.Key;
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
