using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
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
    public static readonly TimeSpan DelayTolerance = TimeSpan.FromMinutes(2);

    private readonly List<StepRun> _stepRuns = [];
    private readonly List<Approval> _approvals = [];
    private readonly List<ItemRun> _itemRuns = [];
    private readonly List<StepOutputVersion> _outputVersions = [];
    private readonly List<ConditionEvaluation> _evaluations = [];
    private readonly List<StepPollAttempt> _pollAttempts = [];
    private readonly List<CallbackWait> _callbackWaits = [];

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

    /// <summary>Gatilho encadeado: a execução da automação de origem cujo término disparou esta (RN-G03).</summary>
    public Guid? OriginRunId { get; private set; }

    /// <summary>O gatilho que disparou esta execução (agendado ou encadeado).</summary>
    public Guid? TriggerId { get; private set; }
    public string? StartFromStepKey { get; private set; }

    /// <summary>Numa execução retomada: de onde veio, a etapa escolhida e os ajustes só desta execução (RN-E13, RN-E14).</summary>
    public ResumeOrigin? ResumeOrigin { get; private set; }

    /// <summary>A etapa que roda quando a execução voltar a andar; ao terminar, a etapa em que parou.</summary>
    public string? NextStepKey { get; private set; }
    public Guid? NextWorkspaceId { get; private set; }
    public DateTime? ResumeAtUtc { get; private set; }

    /// <summary>Por que a execução está Aguardando; nulo fora desse estado (RN-H23).</summary>
    public WaitReason? WaitReason { get; private set; }

    /// <summary>Quando o último callback chegou. Também marca a execução como alterada ao consumir o token, para a versão otimista serializar quem chega junto (RN-H38).</summary>
    public DateTime? LastCallbackAtUtc { get; private set; }

    public bool CancellationRequested { get; private set; }
    public string? CancellationReason { get; private set; }
    public IReadOnlyList<string> PartialChanges { get; private set; } = [];
    public bool HadOptionalFailure { get; private set; }

    /// <summary>O resultado final (RN-E02), montado quando a execução chega a estado final; nulo enquanto ela não terminou.</summary>
    public RunResult? FinalResult { get; private set; }

    /// <summary>Avisos da entrega das tarefas (ex.: o destino foi excluído no meio da execução); a execução não muda de estado por causa deles.</summary>
    public IReadOnlyList<string> DeliveryWarnings { get; private set; } = [];

    /// <summary>Quando o log completo e os artefatos foram apagados pela retenção (RN-E11); o registro, os resumos e o resultado final ficam.</summary>
    public DateTime? LogPurgedAtUtc { get; private set; }

    /// <summary>Em repetição por item: a etapa que abre o bloco em andamento e o item atual (RN-S17).</summary>
    public string? ActiveRepeatStepKey { get; private set; }
    public int? NextItemIndex { get; private set; }

    public IReadOnlyList<StepRun> StepRuns => _stepRuns;
    public IReadOnlyList<Approval> Approvals => _approvals;
    public IReadOnlyList<ItemRun> ItemRuns => _itemRuns;
    public IReadOnlyList<StepOutputVersion> OutputVersions => _outputVersions;
    public IReadOnlyList<ConditionEvaluation> ConditionEvaluations => _evaluations;
    public IReadOnlyList<StepPollAttempt> PollAttempts => _pollAttempts;
    public IReadOnlyList<CallbackWait> CallbackWaits => _callbackWaits;

    public Approval? PendingApproval => _approvals.FirstOrDefault(a => a.IsPending);
    public ItemRun? CurrentItem => ActiveRepeatStepKey is null ? null : _itemRuns.FirstOrDefault(i => i.RepeatStepKey == ActiveRepeatStepKey && i.Index == NextItemIndex);

    public bool IsFinal => State.IsFinal();

    /// <summary>Alguma etapa rodou em modo "sem restrições": a execução e o resultado carregam o selo de alerta (RN-P04).</summary>
    public bool WasUnrestricted => _stepRuns.Any(s => s.Details is { Unrestricted: true });

    private Run() { }

    private Run(Guid id) : base(id) { }

    public static Run Create(
        Guid automationId, string automationName, int automationVersion, string? definitionSnapshotJson, TriggerKind trigger,
        bool isTest, AutomationPriority priority, DateTime scheduledAtUtc, IReadOnlyDictionary<string, string>? variables,
        string? entryStepKey, Guid? entryWorkspaceId, DateTime nowUtc, Guid? rerunOfId = null, string? startFromStepKey = null,
        Guid? originRunId = null, Guid? triggerId = null)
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
            OriginRunId = originRunId,
            TriggerId = triggerId,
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
        WaitReason = null;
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

        // Cada consulta de uma etapa de polling é outra passagem pela fila, mas da mesma passagem pela etapa (RN-H22, RN-H23).
        var polling = _stepRuns.FirstOrDefault(s => s.IsOpen && s.Poll is not null && s.StepKey == stepKey && s.ItemIndex == itemIndex);
        if (polling is not null)
        {
            polling.SetPoll(polling.Poll! with { InFlight = true, NextPollAtUtc = null });
            return polling;
        }

        // A etapa que já teve a inicial aceita volta da espera pela mesma passagem: a inicial não é reenviada (RN-H31).
        var awaiting = _stepRuns.FirstOrDefault(s => s.IsOpen && s.StepKey == stepKey && s.ItemIndex == itemIndex
                                                     && _callbackWaits.Any(w => w.StepRunId == s.Id && w.Accepted && w.Status != CallbackStatus.Cancelled));
        if (awaiting is not null)
            return awaiting;

        var stepRun = new StepRun(stepId, stepKey, itemIndex, AttemptsFor(stepKey, itemIndex) + 1, nowUtc, CurrentRevision(stepKey, itemIndex));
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
        if (details?.Artifacts?.PullRequestUrl is { } pullRequest)
            AddEvent(new PullRequestOpened(Id, AutomationId, stepRun.StepKey, pullRequest));

        return Result.Success;
    }

    public ErrorOr<Success> WaitUntil(DateTime resumeAtUtc, DateTime nowUtc, WaitReason reason = Enums.WaitReason.Delay)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "pôr em espera");

        ResumeAtUtc = resumeAtUtc;
        WaitReason = reason;
        ChangeState(RunState.Waiting);
        return Result.Success;
    }

    // ---------- polling (RN-H16 a RN-H28)

    /// <summary>A consulta de uma etapa de polling em andamento (a passagem aberta que tem estado de espera).</summary>
    public StepRun? OpenPollStep => _stepRuns.FirstOrDefault(s => s.IsOpen && s.Poll is not null);

    /// <summary>Grava o estado da etapa de polling e a consulta feita; mantém as 50 últimas mais a que satisfez a condição (RN-H24).</summary>
    public void RecordPoll(Guid stepRunId, PollReport report, DateTime nowUtc)
    {
        var stepRun = _stepRuns.FirstOrDefault(s => s.Id == stepRunId);
        if (stepRun is null)
            return;

        var state = report.State with { InFlight = false };
        if (report.Attempt is { } record)
        {
            var manual = stepRun.Poll?.ManualPending == true;
            var by = stepRun.Poll?.ManualBy;
            var attempt = new StepPollAttempt(stepRunId, state.Attempts, record, manual, by);
            _pollAttempts.Add(attempt);
            state = state with { ManualPending = false, ManualBy = null };

            var keep = _pollAttempts.Where(a => a.StepRunId == stepRunId)
                .OrderByDescending(a => a.Number).Take(StepPollAttempt.KeepLast).Select(a => a.Id).ToHashSet();
            var excess = _pollAttempts.Where(a => a.StepRunId == stepRunId && !keep.Contains(a.Id) && a.Result != PollAttemptResult.Success).ToList();
            foreach (var old in excess)
                _pollAttempts.Remove(old);
            state = state with { AttemptsPruned = state.AttemptsPruned + excess.Count };

            AddEvent(new PollAttemptRecorded(Id, AutomationId, stepRun.StepKey, stepRunId, attempt.Number, record.HttpStatus, record.Result, state.NextPollAtUtc));
        }

        stepRun.SetPoll(state);
    }

    /// <summary>O prazo da espera (ou o máximo de consultas) venceu com a ação "expirar": a execução termina Expirada (RN-H21).</summary>
    public ErrorOr<Success> ExpirePoll(string reason, DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "expirar a espera de");

        Conclude(RunState.Expired, reason, nowUtc);
        return Result.Success;
    }

    /// <summary>A consulta não decidiu: grava o estado e estaciona a execução em Aguardando até a próxima (RN-H23).</summary>
    public ErrorOr<Success> WaitForPoll(Guid stepRunId, PollReport report, DateTime nextPollAtUtc, DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "pôr em espera de consulta");

        RecordPoll(stepRunId, report with { State = report.State with { NextPollAtUtc = nextPollAtUtc } }, nowUtc);
        return WaitUntil(nextPollAtUtc, nowUtc, Enums.WaitReason.Polling);
    }

    /// <summary>
    /// Devolve à fila a espera de consulta: pelo job, ao vencer, ou pelo usuário ("Consultar agora"). A transição Aguardando →
    /// Na fila é única, então duas chamadas simultâneas resultam em uma só consulta (RN-H23, RN-H25).
    /// </summary>
    /// <param name="manualBy">Quem pediu a consulta; nulo na retomada agendada.</param>
    public ErrorOr<Success> ResumePoll(DateTime nowUtc, bool manual, string? manualBy, TimeSpan minInterval)
    {
        var open = OpenPollStep;
        if (open?.Poll is null || State is RunState.Running or RunState.Queued || open.Poll.InFlight)
            return RunErrors.PollInFlight;
        if (State != RunState.Waiting || WaitReason != Enums.WaitReason.Polling)
            return RunErrors.NotWaitingForPoll;

        if (manual && open.Poll.LastPollEndedAtUtc is { } ended && ended + minInterval > nowUtc)
            return RunErrors.PollTooSoon((int)minInterval.TotalSeconds);

        if (manual)
            open.SetPoll(open.Poll with { ManualPending = true, ManualBy = manualBy });

        return Queue(nowUtc);
    }

    // ---------- callback (RN-H29 a RN-H44)

    /// <summary>A espera de callback da etapa (e item) nesta refação, se houver e não estiver cancelada.</summary>
    public CallbackWait? CallbackWaitFor(string stepKey, int? itemIndex, int revision)
        => _callbackWaits.LastOrDefault(w => w.StepKey == stepKey && w.ItemIndex == itemIndex && w.Revision == revision && w.Status != CallbackStatus.Cancelled);

    public CallbackWait? CallbackWaitOf(Guid stepRunId) => _callbackWaits.LastOrDefault(w => w.StepRunId == stepRunId);

    /// <summary>A espera que a execução aguarda agora: Aguardando com o motivo "chamada" e a inicial já aceita.</summary>
    public CallbackWait? PendingCallbackWait
        => State == RunState.Waiting && WaitReason == Enums.WaitReason.Callback
            ? _callbackWaits.FirstOrDefault(w => w.Status == CallbackStatus.Pending && w.Accepted)
            : null;

    /// <summary>
    /// Cria a espera da passagem (antes de enviar a requisição inicial, RN-H31) ou reaproveita a da mesma etapa, item e refação, que
    /// mantém o mesmo token entre as tentativas da inicial (RN-H30). O prazo provisório vale até a inicial ser aceita.
    /// </summary>
    public ErrorOr<CallbackWait> OpenCallbackWait(StepRun stepRun, Func<Guid, string> tokenHashOf, StepCallback callback, DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "abrir a espera de callback de");

        var existing = CallbackWaitFor(stepRun.StepKey, stepRun.ItemIndex, stepRun.Revision);
        if (existing is not null)
        {
            existing.Rebind(stepRun.Id);
            return existing;
        }

        var id = Guid.NewGuid();
        var wait = new CallbackWait(id, stepRun.Id, stepRun.StepKey, stepRun.ItemIndex, stepRun.Revision, tokenHashOf(id), nowUtc + callback.Deadline,
            callback.MaxExtensions, callback.OnExpire == CallbackOnExpire.Continue, nowUtc);
        _callbackWaits.Add(wait);
        return wait;
    }

    /// <summary>
    /// A requisição inicial foi aceita: o prazo começa a contar e a execução espera o callback sem ocupar vaga (RN-H32). Se o
    /// callback chegou antes da aceita (RN-H38), a execução já volta à fila com o que veio.
    /// </summary>
    public ErrorOr<Success> WaitForCallback(Guid stepRunId, TimeSpan deadline, DateTime nowUtc)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "pôr em espera de callback");

        var wait = CallbackWaitOf(stepRunId);
        if (wait is null)
            return RunErrors.NotWaitingForCallback;

        wait.MarkAccepted(nowUtc, deadline);
        AddEvent(new CallbackWaiting(Id, AutomationId, wait.StepKey, stepRunId, wait.ExpiresAtUtc));

        if (wait.Status == CallbackStatus.Consumed)
            return Queue(nowUtc);

        return WaitUntil(wait.ExpiresAtUtc, nowUtc, Enums.WaitReason.Callback);
    }

    /// <summary>
    /// Consome o token de uma espera: pendente e dentro do prazo, uma única vez (RN-H38). Quem chega depois, ou cancelado, expirado ou
    /// de uma execução já final, recebe a rejeição genérica (RN-H36). Se a inicial já foi aceita, devolve a execução à fila no mesmo commit.
    /// </summary>
    public ErrorOr<Success> ReceiveCallback(string tokenHash, string payloadJson, DateTime nowUtc, bool manual = false, string? by = null)
    {
        var wait = _callbackWaits.FirstOrDefault(w => w.TokenHash == tokenHash);
        return wait is null ? RunErrors.CallbackRejected : Consume(wait, payloadJson, nowUtc, manual, by);
    }

    /// <summary>Callback manual (RN-H40): a espera tem de estar pendente e aceita, e consome o token como um callback real.</summary>
    public ErrorOr<Success> ReceiveManualCallback(Guid stepRunId, string payloadJson, DateTime nowUtc, string by)
    {
        var wait = PendingCallbackWait;
        if (wait is null || wait.StepRunId != stepRunId)
            return RunErrors.NotWaitingForCallback;

        var consumed = Consume(wait, payloadJson, nowUtc, manual: true, by);
        return consumed.IsError && consumed.FirstError == RunErrors.CallbackRejected ? RunErrors.NotWaitingForCallback : consumed;
    }

    private ErrorOr<Success> Consume(CallbackWait wait, string payloadJson, DateTime nowUtc, bool manual, string? by)
    {
        if (IsFinal || !wait.Consume(payloadJson, nowUtc, manual, by))
            return RunErrors.CallbackRejected;

        LastCallbackAtUtc = nowUtc;
        AddEvent(new CallbackReceived(Id, AutomationId, wait.StepKey, wait.StepRunId, manual));

        // Antes da inicial aceita (ou com a execução ainda rodando a etapa) só guarda; a retomada vem da aceita (RN-H38).
        return wait.Accepted && State == RunState.Waiting && WaitReason == Enums.WaitReason.Callback
            ? Queue(nowUtc)
            : Result.Success;
    }

    /// <summary>
    /// O prazo venceu (RN-H32). Ação "expirar": a execução termina Expirada. Ação "seguir": a espera expira e a execução volta à
    /// fila para a etapa concluir com <c>sem_resposta</c>. A transição Pendente → Expirada é única, então rodar o job duas vezes não duplica.
    /// </summary>
    public ErrorOr<Success> ExpireCallback(DateTime nowUtc)
    {
        var wait = PendingCallbackWait;
        if (wait is null)
            return RunErrors.NotWaitingForCallback;
        if (wait.ExpiresAtUtc > nowUtc)
            return RunErrors.NotWaitingForCallback;

        var follow = wait.FollowOnExpire;
        wait.Expire();
        AddEvent(new CallbackExpired(Id, AutomationId, wait.StepKey, follow));

        if (follow)
            return Queue(nowUtc);

        const string reason = "prazo do callback esgotado";
        foreach (var open in _stepRuns.Where(s => s.IsOpen))
            open.Finish(StepRunState.Failed, null, new StepFailure(FailureKind.Permanent, "O prazo para o callback esgotou sem que o serviço chamasse."), nowUtc);

        Conclude(RunState.Expired, reason, nowUtc);
        return Result.Success;
    }

    /// <summary>Avisa uma única vez, 1 h antes do prazo, que o callback ainda não chegou (RN-H43); a prorrogação rearma o aviso.</summary>
    public bool WarnCallbackExpiring(TimeSpan before, DateTime nowUtc)
    {
        var wait = PendingCallbackWait;
        if (wait is null || wait.WarnedAtUtc is not null || wait.ExpiresAtUtc - before > nowUtc)
            return false;

        wait.MarkWarned(nowUtc);
        AddEvent(new CallbackExpiringSoon(Id, AutomationId, wait.StepKey, wait.ExpiresAtUtc));
        return true;
    }

    /// <summary>Prorroga o prazo da espera pendente, até o limite da etapa; espera já concluída é recusada (RN-H32, RN-S28).</summary>
    public ErrorOr<Success> ExtendCallback(TimeSpan by, DateTime nowUtc)
    {
        var wait = PendingCallbackWait;
        if (wait is null)
            return RunErrors.NotWaitingForCallback;
        if (by < ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects.StepCallback.MinExtension || by > ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects.StepCallback.MaxExtension)
            return RunErrors.InvalidCallbackExtension;
        if (wait.Extensions >= wait.MaxExtensions)
            return RunErrors.CallbackExtensionLimitReached(wait.MaxExtensions);

        // Quem prorroga um prazo já vencido recomeça a contagem de agora (RN-H32).
        var baseline = wait.ExpiresAtUtc < nowUtc ? nowUtc : wait.ExpiresAtUtc;
        wait.Extend(baseline + by);
        ResumeAtUtc = wait.ExpiresAtUtc;
        AddEvent(new CallbackExtended(Id, AutomationId, wait.StepKey, wait.ExpiresAtUtc));
        return Result.Success;
    }

    /// <summary>
    /// A passagem acabou em falha: sem nova tentativa (<paramref name="willRetry"/> falso) o token deixa de valer e nenhuma espera
    /// fica pendente (RN-H31); com nova tentativa, a espera continua e a inicial é reenviada com o mesmo token (RN-H30).
    /// </summary>
    public void CallbackStepFailed(Guid stepRunId, bool willRetry)
    {
        if (willRetry)
            return;

        CallbackWaitOf(stepRunId)?.Cancel();
    }

    private void CancelCallbackWaits()
    {
        foreach (var wait in _callbackWaits)
            wait.Cancel();
    }

    /// <summary>
    /// Para a execução esperando o usuário aprovar a saída de <paramref name="sourceStepRunId"/> antes de rodar
    /// <paramref name="nextStepKey"/> (RN-S08). Expira em <paramref name="expiresAtUtc"/> (RN-S09).
    /// </summary>
    public ErrorOr<Success> RequestApproval(Guid sourceStepRunId, string nextStepKey, DateTime expiresAtUtc, DateTime nowUtc, ApprovalPolicy? policy = null)
    {
        if (State != RunState.Running)
            return RunErrors.InvalidTransition(State, "pedir aprovação de");

        var source = _stepRuns.FirstOrDefault(s => s.Id == sourceStepRunId);
        if (source is null)
            return RunErrors.InvalidTransition(State, "pedir aprovação sem uma etapa de origem em");

        _approvals.Add(new Approval(source.Id, source.StepKey, source.ItemIndex, nextStepKey, nowUtc, expiresAtUtc, policy));
        WaitReason = Enums.WaitReason.Approval;
        ChangeState(RunState.AwaitingApproval);
        AddEvent(new ApprovalRequested(Id, AutomationId, source.StepKey, nextStepKey, expiresAtUtc));
        return Result.Success;
    }

    /// <summary>
    /// Aprova e volta à fila. Com <paramref name="editedOutput"/>, a saída da etapa anterior ganha uma nova versão que passa a
    /// valer para as etapas seguintes; a original continua no histórico (RN-S08).
    /// </summary>
    public ErrorOr<Success> Approve(StepOutput? editedOutput, DateTime nowUtc)
    {
        var approval = PendingApproval;
        if (State != RunState.AwaitingApproval || approval is null)
            return RunErrors.NotAwaitingApproval;

        if (editedOutput is not null)
        {
            var source = _stepRuns.First(s => s.Id == approval.StepRunId);
            var versions = _outputVersions.Where(v => v.StepRunId == source.Id).ToList();
            if (versions.Count == 0 && source.Output is not null)
                _outputVersions.Add(new StepOutputVersion(source.Id, 1, source.Output, false, source.FinishedAtUtc ?? nowUtc));

            _outputVersions.Add(new StepOutputVersion(source.Id, _outputVersions.Count(v => v.StepRunId == source.Id) + 1, editedOutput, true, nowUtc));
        }

        approval.Decide(ApprovalDecision.Approved, null, nowUtc);
        AddEvent(new ApprovalResolved(Id, AutomationId, ApprovalDecision.Approved));
        return Queue(nowUtc);
    }

    /// <summary>Rejeita encerrando: a execução termina Rejeitada, com motivo opcional, e não conta como falha (RN-S22, RN-S23).</summary>
    public ErrorOr<Success> RejectAndEnd(string? reason, DateTime nowUtc)
    {
        var approval = PendingApproval;
        if (State != RunState.AwaitingApproval || approval is null)
            return RunErrors.NotAwaitingApproval;

        var clean = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        approval.Decide(ApprovalDecision.RejectedEnd, clean, nowUtc);
        AddEvent(new ApprovalResolved(Id, AutomationId, ApprovalDecision.RejectedEnd));
        return Finish(RunState.Rejected, clean ?? "rejeitada pelo usuário", nowUtc);
    }

    /// <summary>
    /// Rejeita pedindo para refazer a etapa anterior: o comentário é obrigatório e as refações têm limite por etapa
    /// (RN-S24, RN-S25). A etapa volta à fila e, ao terminar, a aprovação é pedida outra vez.
    /// </summary>
    public ErrorOr<Success> RejectAndRedo(string? comment, int maxRedo, Guid? workspaceId, DateTime nowUtc)
    {
        var approval = PendingApproval;
        if (State != RunState.AwaitingApproval || approval is null)
            return RunErrors.NotAwaitingApproval;
        if (string.IsNullOrWhiteSpace(comment))
            return RunErrors.RedoCommentRequired;
        if (CurrentRevision(approval.SourceStepKey, approval.ItemIndex) >= maxRedo)
            return RunErrors.RedoLimitReached(maxRedo);

        approval.Decide(ApprovalDecision.RejectedRedo, comment.Trim(), nowUtc);
        AddEvent(new ApprovalResolved(Id, AutomationId, ApprovalDecision.RejectedRedo));
        SetNextStep(approval.SourceStepKey, workspaceId);
        return Queue(nowUtc);
    }

    /// <summary>O prazo da aprovação passou: a execução termina Expirada (RN-S09).</summary>
    public ErrorOr<Success> ExpireApproval(DateTime nowUtc)
    {
        var approval = PendingApproval;
        if (State != RunState.AwaitingApproval || approval is null)
            return RunErrors.NotAwaitingApproval;

        approval.Decide(ApprovalDecision.Expired, null, nowUtc);
        AddEvent(new ApprovalResolved(Id, AutomationId, ApprovalDecision.Expired));
        return Finish(RunState.Expired, "aprovação não respondida no prazo", nowUtc);
    }

    /// <summary>
    /// O prazo passou e a política da ligação manda seguir: a aprovação é dada automaticamente e a execução volta à fila
    /// (RN-S26). A transição só existe enquanto a aprovação está pendente, então rodar o job duas vezes não duplica.
    /// </summary>
    public ErrorOr<Success> AutoApproveOnExpiry(DateTime nowUtc)
    {
        var approval = PendingApproval;
        if (State != RunState.AwaitingApproval || approval is null)
            return RunErrors.NotAwaitingApproval;

        approval.Decide(ApprovalDecision.AutoApproved, "prazo vencido", nowUtc);
        AddEvent(new ApprovalResolved(Id, AutomationId, ApprovalDecision.AutoApproved));
        return Queue(nowUtc);
    }

    /// <summary>Prorroga o prazo da aprovação pendente, até o limite da política (RN-S28).</summary>
    public ErrorOr<Success> ExtendApproval(TimeSpan by, DateTime nowUtc)
    {
        var approval = PendingApproval;
        if (State != RunState.AwaitingApproval || approval is null)
            return RunErrors.NotAwaitingApproval;
        if (by < TimeSpan.FromMinutes(1) || by > TimeSpan.FromDays(30))
            return RunErrors.InvalidApprovalExtension;
        if (approval.ExtensionCount >= approval.MaxExtensions)
            return RunErrors.ApprovalExtensionLimitReached(approval.MaxExtensions);

        // Quem prorroga um prazo já vencido recomeça a contagem de agora, não do vencimento antigo.
        var baseline = approval.ExpiresAtUtc < nowUtc ? nowUtc : approval.ExpiresAtUtc;
        approval.Extend(baseline + by - approval.ExpiresAtUtc);
        AddEvent(new ApprovalExtended(Id, AutomationId, approval.ExpiresAtUtc));
        return Result.Success;
    }

    /// <summary>Avisa uma única vez que a aprovação está para expirar.</summary>
    public bool WarnApprovalExpiring(DateTime nowUtc)
    {
        var approval = PendingApproval;
        if (State != RunState.AwaitingApproval || approval is null || approval.WarnedAtUtc is not null)
            return false;

        approval.MarkWarned(nowUtc);
        AddEvent(new ApprovalExpiringSoon(Id, AutomationId, approval.ExpiresAtUtc));
        return true;
    }

    /// <summary>
    /// A refação pendente da etapa, se houver: devolve o pedido (saída recusada e comentário) uma única vez, para a nova
    /// passagem recebê-los na instrução.
    /// </summary>
    public (StepOutput? Previous, string Comment)? TakePendingRedo(string stepKey, int? itemIndex)
    {
        var approval = _approvals.LastOrDefault(a =>
            a.Decision == ApprovalDecision.RejectedRedo && !a.RedoConsumed && a.SourceStepKey == stepKey && a.ItemIndex == itemIndex);
        if (approval is null)
            return null;

        approval.ConsumeRedo();
        return (_stepRuns.FirstOrDefault(s => s.Id == approval.StepRunId)?.Output, approval.Comment ?? string.Empty);
    }

    /// <summary>Quantas vezes a etapa (e o item) já foi refeita por rejeição.</summary>
    public int CurrentRevision(string stepKey, int? itemIndex)
        => _approvals.Count(a => a.Decision == ApprovalDecision.RejectedRedo && a.SourceStepKey == stepKey && a.ItemIndex == itemIndex);

    /// <summary>Guarda as avaliações das condições da passagem, antes de decidir o próximo passo (RN-S05).</summary>
    public void RecordEvaluations(Guid stepRunId, IEnumerable<EvaluationRecord> records, DateTime nowUtc)
    {
        foreach (var record in records)
            _evaluations.Add(new ConditionEvaluation(stepRunId, record.LinkIndex, record.Kind, record.Result, record.Reason, nowUtc));
    }

    public IReadOnlyList<ConditionEvaluation> EvaluationsFor(Guid stepRunId) => _evaluations.Where(e => e.StepRunId == stepRunId).ToList();

    // ---------- repetição por item (RN-S17 a RN-S21)

    /// <summary>
    /// Abre o bloco de repetição da etapa: um item por valor, os primeiros <paramref name="maxItems"/> a processar e os demais
    /// como "não processados". O primeiro item começa já.
    /// </summary>
    public void BeginRepeat(string repeatStepKey, IReadOnlyList<string> values, int maxItems)
    {
        _itemRuns.RemoveAll(i => i.RepeatStepKey == repeatStepKey);
        for (var index = 0; index < values.Count; index++)
            _itemRuns.Add(new ItemRun(repeatStepKey, index, values[index], index < maxItems ? ItemRunState.Pending : ItemRunState.NotProcessed));

        var first = _itemRuns.FirstOrDefault(i => i.RepeatStepKey == repeatStepKey && i.State == ItemRunState.Pending);
        if (first is null)
        {
            ActiveRepeatStepKey = null;
            NextItemIndex = null;
            return;
        }

        first.Start();
        ActiveRepeatStepKey = repeatStepKey;
        NextItemIndex = first.Index;
    }

    public void CompleteCurrentItem(string? summary, string? fieldsJson) => CurrentItem?.Succeed(summary, fieldsJson);

    public void FailCurrentItem(string message) => CurrentItem?.Fail(message);

    /// <summary>Passa ao próximo item a processar; sem mais itens, fecha o bloco. Devolve se há próximo item.</summary>
    public bool AdvanceItem()
    {
        var next = _itemRuns.Where(i => i.RepeatStepKey == ActiveRepeatStepKey && i.State == ItemRunState.Pending).OrderBy(i => i.Index).FirstOrDefault();
        if (next is null)
        {
            ActiveRepeatStepKey = null;
            NextItemIndex = null;
            return false;
        }

        next.Start();
        NextItemIndex = next.Index;
        return true;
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

        // Consulta de polling em voo: conta como falha consecutiva e a seguinte é agendada, sem reenviar a inicial (RN-H23).
        if (OpenPollStep is { Poll: { InFlight: true } poll } polling)
        {
            var next = poll with { Attempts = poll.Attempts + 1, ConsecutiveFailures = poll.ConsecutiveFailures + 1, LastPollEndedAtUtc = nowUtc };
            var interrupted = new PollAttemptRecord(nowUtc, 0, null, PollAttemptResult.Error, "Interrompida: o Noctua foi reiniciado durante a consulta.");
            return WaitForPoll(polling.Id, new PollReport(next, interrupted), nowUtc, nowUtc);
        }

        foreach (var open in _stepRuns.Where(s => s.IsOpen))
            open.Finish(StepRunState.Failed, null, StepFailure.Interrupted, nowUtc);

        return canRetry
            ? Queue(nowUtc)
            : Finish(RunState.Failed, StepFailure.Interrupted.Message, nowUtc);
    }

    // ---------- resultado e entrega

    public void SetResult(RunResult result) => FinalResult = result;

    /// <summary>O detalhe das consultas de polling vai junto com o log; o contador (<c>PollState.Attempts</c>) e o resultado da etapa ficam (RN-H24, RN-E11).</summary>
    public void MarkLogPurged(DateTime nowUtc)
    {
        LogPurgedAtUtc ??= nowUtc;
        foreach (var kept in _stepRuns.Where(s => s.Poll is { AttemptsPruned: var pruned } && _pollAttempts.Any(a => a.StepRunId == s.Id)))
            kept.SetPoll(kept.Poll! with { AttemptsPruned = kept.Poll.Attempts });

        _pollAttempts.Clear();

        foreach (var wait in _callbackWaits)
            wait.ClearPayload();
    }

    public void AddDeliveryWarning(string warning)
    {
        if (DeliveryWarnings.Contains(warning))
            return;

        DeliveryWarnings = [.. DeliveryWarnings, warning];
        AddEvent(new TaskDeliveryFailed(Id, AutomationId, warning));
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

    /// <summary>Tentativas da etapa (e do item) desde a última refação: a rejeição com "refazer" recomeça a contagem.</summary>
    public int AttemptsFor(string stepKey, int? itemIndex)
    {
        var revision = CurrentRevision(stepKey, itemIndex);
        return _stepRuns.Where(s => s.StepKey == stepKey && s.ItemIndex == itemIndex && s.State != StepRunState.Reused && s.Revision == revision)
            .Select(s => s.Attempt).DefaultIfEmpty(0).Max();
    }

    public StepRun? LastStepRun => _stepRuns.OrderBy(s => s.StartedAtUtc).LastOrDefault(s => s.State != StepRunState.Reused);

    /// <summary>
    /// Nova execução que retoma <paramref name="original"/> a partir de uma etapa que ela percorreu (RN-E12): as saídas
    /// anteriores do caminho original entram como reaproveitadas, sem chamar o Claude nem consumir uso (RN-E13), e os ajustes
    /// de instrução e de variáveis valem só para esta execução. Usa a versão da automação da original (RN-E08).
    /// </summary>
    public static ErrorOr<Run> CreateResumed(
        Run original, AutomationDocument definition, string fromStepKey, string? instructionOverride,
        IReadOnlyDictionary<string, string>? variableOverrides, AutomationPriority priority, DateTime scheduledAtUtc, DateTime nowUtc,
        TriggerKind trigger = TriggerKind.Rerun)
    {
        var plan = RunResume.Plan(original, definition, fromStepKey);
        if (plan.IsError)
            return plan.Errors;

        var start = RunFlow.FindStep(definition, plan.Value.StartStepKey);
        if (start is null)
            return RunErrors.StepMissing(plan.Value.StartStepKey);

        var overrides = variableOverrides is null ? new Dictionary<string, string>() : new Dictionary<string, string>(variableOverrides);
        var variables = new Dictionary<string, string>(original.Variables);
        foreach (var (name, value) in overrides)
            variables[name] = value;

        var run = Create(
            original.AutomationId, original.AutomationName, original.AutomationVersion, original.DefinitionSnapshotJson, trigger,
            original.IsTest, priority, scheduledAtUtc, variables, start.Key, RunFlow.WritableWorkspace(start), nowUtc,
            rerunOfId: original.Id, startFromStepKey: start.Key);

        run.ResumeOrigin = new ResumeOrigin(
            original.Id, fromStepKey, string.IsNullOrWhiteSpace(instructionOverride) ? null : instructionOverride.Trim(), overrides);

        foreach (var reused in plan.Value.ReusedStepRuns)
            run._stepRuns.Add(StepRun.Reuse(reused.Source, original.Id, reused.Output, nowUtc));
        foreach (var item in plan.Value.ReusedItems)
            run._itemRuns.Add(item.CopyForResume());

        return run;
    }

    /// <summary>A instrução alternativa da retomada, só para a etapa escolhida pelo usuário (RN-E13).</summary>
    public string? InstructionOverrideFor(string stepKey)
        => ResumeOrigin is { InstructionOverride: { } text } origin && origin.FromStepKey == stepKey ? text : null;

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
            _stepRuns.Add(StepRun.Reuse(stepRun, source.Id, RunResume.EffectiveOutput(source, stepRun), nowUtc));

        return Result.Success;
    }

    // ---------- internos

    private void Conclude(RunState finalState, string? reason, DateTime nowUtc)
    {
        FinishedAtUtc = nowUtc;
        Reason = reason;
        ResumeAtUtc = null;
        WaitReason = null;
        CancelCallbackWaits();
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
