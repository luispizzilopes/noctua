using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;

/// <summary>
/// Execução de uma automação: máquina de estados persistida, avançada um passo por vez (ADR-06). Toda transição passa
/// por um método daqui, que recusa o que o diagrama não prevê; os estados finais são imutáveis. Guarda a versão da
/// automação vigente na admissão e só usa essa até o fim (RN-A08, RN-A09).
/// </summary>
public class Run : AggregateRoot<Guid>
{
    /// <summary>Quanto o início real pode passar do previsto antes de a execução contar como atrasada.</summary>
    public static readonly TimeSpan DelayTolerance = TimeSpan.FromMinutes(1);

    private readonly List<StepRun> _stepRuns = [];

    public Guid AutomationId { get; private set; }
    public string AutomationName { get; private set; } = string.Empty;
    public int AutomationVersion { get; private set; }

    /// <summary>Só nas execuções de teste de um Rascunho, que ainda não tem versão registrada: a definição usada.</summary>
    public string? DefinitionSnapshotJson { get; private set; }

    public RunState State { get; private set; }
    public TriggerKind Trigger { get; private set; }
    public bool IsTest { get; private set; }
    public AutomationPriority Priority { get; private set; }
    public IReadOnlyDictionary<string, string> Variables { get; private set; } = new Dictionary<string, string>();

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime ScheduledAtUtc { get; private set; }
    public DateTime? StartedAtUtc { get; private set; }
    public DateTime? FinishedAtUtc { get; private set; }
    public bool WasDelayed { get; private set; }

    /// <summary>Motivo do estado final (ex.: "execução anterior em andamento").</summary>
    public string? Reason { get; private set; }

    public Guid? RerunOfId { get; private set; }
    public string? StartFromStepKey { get; private set; }

    /// <summary>A etapa que roda quando a execução voltar a andar; ao terminar, a etapa em que parou.</summary>
    public string? NextStepKey { get; private set; }
    public Guid? NextWorkspaceId { get; private set; }
    public DateTime? ResumeAtUtc { get; private set; }

    public bool CancellationRequested { get; private set; }
    public string? CancellationReason { get; private set; }
    public IReadOnlyList<string> PartialChanges { get; private set; } = [];
    public bool HadOptionalFailure { get; private set; }

    public IReadOnlyList<StepRun> StepRuns => _stepRuns;

    public bool IsFinal => State.IsFinal();

    /// <summary>Alguma etapa rodou em modo "sem restrições": a execução e o resultado carregam o selo de alerta (RN-P04).</summary>
    public bool WasUnrestricted => _stepRuns.Any(s => s.Details is { Unrestricted: true });

    private Run() { }

    private Run(Guid id) : base(id) { }

    public static Run Create(
        Guid automationId, string automationName, int automationVersion, string? definitionSnapshotJson, TriggerKind trigger,
        bool isTest, AutomationPriority priority, DateTime scheduledAtUtc, IReadOnlyDictionary<string, string>? variables,
        string? entryStepKey, Guid? entryWorkspaceId, DateTime nowUtc, Guid? rerunOfId = null, string? startFromStepKey = null)
    {
        var run = new Run(Guid.NewGuid())
        {
            AutomationId = automationId,
            AutomationName = automationName,
            AutomationVersion = automationVersion,
            DefinitionSnapshotJson = definitionSnapshotJson,
            State = RunState.Scheduled,
            Trigger = trigger,
            IsTest = isTest,
            Priority = priority,
            Variables = variables is null ? new Dictionary<string, string>() : new Dictionary<string, string>(variables),
            CreatedAtUtc = nowUtc,
            ScheduledAtUtc = scheduledAtUtc,
            RerunOfId = rerunOfId,
            StartFromStepKey = startFromStepKey,
            NextStepKey = entryStepKey,
            NextWorkspaceId = entryWorkspaceId
        };

        run.AddEvent(new RunStateChanged(run.Id, automationId, null, RunState.Scheduled));
        return run;
    }

    // ---------- transições

    /// <summary>Entra na fila: a execução agendada, a que terminou um passo, a que acabou a espera ou a aprovada.</summary>
    public ErrorOr<Success> Queue(DateTime nowUtc)
    {
        if (State is not (RunState.Scheduled or RunState.Running or RunState.Waiting or RunState.AwaitingApproval))
            return RunErrors.InvalidTransition(State, "colocar na fila");

        ResumeAtUtc = null;
        ChangeState(RunState.Queued);
        AddEvent(new RunQueued(Id, AutomationId, Priority, ScheduledAtUtc, CreatedAtUtc, NextWorkspaceId));
        return Result.Success;
    }

    public ErrorOr<Success> Start(DateTime nowUtc)
    {
        if (State != RunState.Queued)
            return RunErrors.InvalidTransition(State, "iniciar");

        if (StartedAtUtc is null)
        {
            StartedAtUtc = nowUtc;
            WasDelayed = nowUtc - ScheduledAtUtc >= DelayTolerance;
        }

        ChangeState(RunState.Running);
        AddEvent(new RunStarted(Id, AutomationId));
        return Result.Success;
    }

    /// <summary>Abre a passagem por uma etapa; a tentativa é a seguinte à última da mesma etapa e item.</summary>
    public ErrorOr<StepRun> BeginStep(Guid stepId, string stepKey, int? itemIndex, DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "iniciar uma etapa de");

        var stepRun = new StepRun(stepId, stepKey, itemIndex, AttemptsFor(stepKey, itemIndex) + 1, nowUtc);
        _stepRuns.Add(stepRun);
        return stepRun;
    }

    /// <summary>Registra o resultado de uma passagem por uma etapa. A execução continua Em andamento até o próximo passo ser decidido.</summary>
    public ErrorOr<Success> CompleteStep(
        Guid stepRunId, StepRunState state, StepOutput? output, StepFailure? failure, DateTime nowUtc, StepRunDetails? details = null)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "concluir uma etapa de");

        var stepRun = _stepRuns.FirstOrDefault(s => s.Id == stepRunId);
        if (stepRun is null || !stepRun.IsOpen || state is StepRunState.Running or StepRunState.Reused)
            return RunErrors.InvalidTransition(State, "concluir uma etapa inexistente ou já encerrada de");

        stepRun.Finish(state, output, failure, nowUtc, details);
        AddEvent(new StepCompleted(Id, AutomationId, stepRun.StepKey, state));

        foreach (var blocked in details?.BlockedActions ?? [])
            AddEvent(new ActionBlocked(Id, AutomationId, stepRun.StepKey, blocked.Tool, blocked.Target));
        if (details is { SwitchedFromModel: { } from, EffectiveModel: { } to })
            AddEvent(new ModelSwitched(Id, AutomationId, stepRun.StepKey, from, to));
        if (failure is { Kind: FailureKind.UsageLimit })
            AddEvent(new UsageLimitReached(Id, AutomationId, failure.RetryAfterUtc));

        return Result.Success;
    }

    public ErrorOr<Success> WaitUntil(DateTime resumeAtUtc, DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "pôr em espera");

        ResumeAtUtc = resumeAtUtc;
        ChangeState(RunState.Waiting);
        return Result.Success;
    }

    public ErrorOr<Success> RequestApproval(DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "pedir aprovação de");

        ChangeState(RunState.AwaitingApproval);
        return Result.Success;
    }

    /// <summary>
    /// Termina a execução. Concluída (e suas variantes) só a partir de Em andamento; Rejeitada e Expirada, de Aguardando
    /// aprovação; Falhou vale para qualquer estado não final (ex.: a versão da automação sumiu).
    /// </summary>
    public ErrorOr<Success> Finish(RunState finalState, string? reason, DateTime nowUtc)
    {
        var allowed = finalState switch
        {
            RunState.Completed or RunState.CompletedWithoutAction or RunState.CompletedWithFailures => State == RunState.Running,
            RunState.Rejected or RunState.Expired => State == RunState.AwaitingApproval,
            RunState.Failed => !IsFinal,
            _ => false
        };
        if (!allowed)
            return RunErrors.InvalidTransition(State, $"terminar como {finalState}");

        Conclude(finalState, reason, nowUtc);
        return Result.Success;
    }

    /// <summary>Cancela uma execução não final; a etapa em curso fica Cancelada e nada do que foi feito é desfeito (RN-E04).</summary>
    public ErrorOr<Success> Cancel(string? reason, DateTime nowUtc, StepRunDetails? openStepDetails = null)
    {
        if (IsFinal)
            return RunErrors.InvalidTransition(State, "cancelar");

        foreach (var open in _stepRuns.Where(s => s.IsOpen))
            open.Finish(StepRunState.Cancelled, null, null, nowUtc, openStepDetails);

        Conclude(RunState.Cancelled, reason ?? CancellationReason, nowUtc);
        return Result.Success;
    }

    /// <summary>
    /// Pede o cancelamento de uma execução que está rodando uma etapa: o aviso fica gravado e quem está executando
    /// termina a execução como Cancelada ao fim do passo.
    /// </summary>
    public ErrorOr<Success> RequestCancellation(string? reason)
    {
        if (IsFinal)
            return RunErrors.InvalidTransition(State, "cancelar");

        CancellationRequested = true;
        CancellationReason ??= reason;
        return Result.Success;
    }

    public ErrorOr<Success> Skip(string reason, DateTime nowUtc)
    {
        if (State != RunState.Scheduled)
            return RunErrors.InvalidTransition(State, "pular");

        Conclude(RunState.Skipped, reason, nowUtc);
        return Result.Success;
    }

    /// <summary>
    /// O processo reiniciou no meio da etapa (RN-L08): a passagem aberta vira falha temporária "interrompida" e a execução
    /// volta à fila para nova tentativa, ou falha se as tentativas acabaram.
    /// </summary>
    public ErrorOr<Success> MarkInterrupted(bool canRetry, DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "marcar como interrompida");

        foreach (var open in _stepRuns.Where(s => s.IsOpen))
            open.Finish(StepRunState.Failed, null, StepFailure.Interrupted, nowUtc);

        return canRetry
            ? Queue(nowUtc)
            : Finish(RunState.Failed, StepFailure.Interrupted.Message, nowUtc);
    }

    // ---------- dados do avanço

    public void SetNextStep(string? stepKey, Guid? workspaceId)
    {
        NextStepKey = stepKey;
        NextWorkspaceId = workspaceId;
    }

    public void AddPartialChanges(IEnumerable<string> changes)
        => PartialChanges = PartialChanges.Concat(changes).Distinct().ToList();

    public void RecordOptionalFailure() => HadOptionalFailure = true;

    public int AttemptsFor(string stepKey, int? itemIndex)
        => _stepRuns.Where(s => s.StepKey == stepKey && s.ItemIndex == itemIndex && s.State != StepRunState.Reused)
            .Select(s => s.Attempt).DefaultIfEmpty(0).Max();

    public StepRun? LastStepRun => _stepRuns.OrderBy(s => s.StartedAtUtc).LastOrDefault(s => s.State != StepRunState.Reused);

    /// <summary>Copia as passagens bem-sucedidas de uma execução anterior como reaproveitadas (RN-E08), antes de ir para a fila.</summary>
    public ErrorOr<Success> ReuseOutputsFrom(Run source, DateTime nowUtc)
    {
        if (State != RunState.Scheduled)
            return RunErrors.InvalidTransition(State, "reaproveitar saídas em");

        var latest = source._stepRuns
            .Where(s => s.State is StepRunState.Succeeded or StepRunState.NothingFound or StepRunState.Reused)
            .GroupBy(s => (s.StepKey, s.ItemIndex))
            .Select(g => g.OrderBy(s => s.StartedAtUtc).Last());

        foreach (var stepRun in latest)
            _stepRuns.Add(StepRun.Reuse(stepRun, nowUtc));

        return Result.Success;
    }

    // ---------- internos

    private void Conclude(RunState finalState, string? reason, DateTime nowUtc)
    {
        FinishedAtUtc = nowUtc;
        Reason = reason;
        ResumeAtUtc = null;
        ChangeState(finalState);
        AddEvent(new RunFinished(Id, AutomationId, finalState, IsTest));
    }

    private void ChangeState(RunState to)
    {
        var from = State;
        State = to;
        AddEvent(new RunStateChanged(Id, AutomationId, from, to));
    }
}
