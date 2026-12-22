using ErrorOr;
using System.Globalization;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

/// <param name="RerunOf">Execução final que está sendo repetida: usa a mesma versão e referencia a original (RN-E08).</param>
/// <param name="Resume">Na reexecução, recomeça de uma etapa que a original percorreu, reaproveitando as saídas anteriores (RN-E12).</param>
/// <param name="OriginRunId">Gatilho encadeado: a execução da automação de origem.</param>
/// <param name="TriggerId">O gatilho que disparou a execução (agendado ou encadeado).</param>
public sealed record AdmissionRequest(
    AutomationAggregate Automation, TriggerKind Trigger, bool IsTest, DateTime? ScheduledAtUtc = null,
    IReadOnlyDictionary<string, string>? Variables = null, Run? RerunOf = null, ResumeAdmission? Resume = null,
    Guid? OriginRunId = null, Guid? TriggerId = null);

/// <summary>A etapa escolhida para retomar e os ajustes que valem só para a nova execução (RN-E13).</summary>
public sealed record ResumeAdmission(
    string FromStepKey, string? InstructionOverride = null, IReadOnlyDictionary<string, string>? VariableOverrides = null);

/// <param name="RunsToSignal">Execuções que estão rodando uma etapa e precisam do sinal de cancelamento depois do commit.</param>
public sealed record AdmissionResult(Run Run, IReadOnlyList<Guid> RunsToSignal);

/// <summary>
/// Ponto único por onde toda origem de execução entra (manual, teste, gatilhos, encadeada, reexecução): fixa a versão,
/// aplica a política de sobreposição (RN-G08, RN-G09) e deixa a execução Na fila. Não grava: quem chama faz o commit.
/// </summary>
public class RunAdmissionService
{
    public const string SkipReason = "execução anterior em andamento";
    public const string ReplacedReason = "substituída por nova execução";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly RunDefinitionLoader _loader;
    private readonly RunCancellationService _cancellation;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly IClaudeCodeRunner _claude;

    /// <summary>Execuções já admitidas nesta unidade de trabalho e ainda não gravadas, por automação e dia: contam no máximo diário (vários gatilhos do mesmo tique).</summary>
    private readonly Dictionary<(Guid Automation, string Day), int> _pendingPerDay = [];

    public RunAdmissionService(
        IUnitOfWork unitOfWork, IClock clock, RunDefinitionLoader loader, RunCancellationService cancellation,
        IInstanceTimeZoneProvider timeZones, IClaudeCodeRunner claude)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _loader = loader;
        _cancellation = cancellation;
        _timeZones = timeZones;
        _claude = claude;
    }

    public async Task<ErrorOr<AdmissionResult>> AdmitAsync(AdmissionRequest request, CancellationToken cancellationToken = default)
    {
        var automation = request.Automation;
        var now = _clock.UtcNow;

        var source = await ResolveDefinitionAsync(request, cancellationToken);
        if (source.IsError)
            return source.Errors;
        var (definition, version, snapshot) = source.Value;

        var created = CreateRun(request, definition, version, snapshot, now);
        if (created.IsError)
            return created.Errors;
        var run = created.Value;

        await _unitOfWork.RunRepository.AddAsync(run, cancellationToken);

        var toSignal = new List<Guid>();
        if (!request.IsTest)
        {
            var previous = await _unitOfWork.RunRepository.ListActiveByAutomationAsync(automation.Id, includeTests: false, cancellationToken);
            if (previous.Count > 0)
            {
                switch (automation.OverlapPolicy)
                {
                    case OverlapPolicy.Skip:
                        return Fail(run.Skip(SkipReason, now), run, toSignal);

                    case OverlapPolicy.CancelPrevious:
                        foreach (var old in previous)
                        {
                            var cancelled = _cancellation.Cancel(old, ReplacedReason);
                            if (cancelled.IsError)
                                return cancelled.Errors;
                            if (cancelled.Value)
                                toSignal.Add(old.Id);
                        }

                        break;
                }
            }
        }

        // Orçamento: depois da sobreposição, antes de entrar na fila (RN-L05). Teste e execução Pulada nunca contam.
        if (!request.IsTest)
        {
            var budget = await CheckBudgetAsync(automation, definition, run.ScheduledAtUtc, cancellationToken);
            if (budget is { } reached)
            {
                automation.RecordBudgetReached(reached.Period, reached.Key);
                return Fail(run.Skip(RunErrors.BudgetReason, now), run, toSignal);
            }
        }

        return Fail(run.Queue(now), run, toSignal);
    }

    private sealed record BudgetHit(BudgetPeriod Period, string Key);

    /// <summary>
    /// Máximo de execuções por dia e custo máximo por mês, ambos no fuso da automação (RN-L05). O custo só vale com chave de API: com a
    /// conta do Claude Code não há custo estimado e o máximo mensal é ignorado.
    /// </summary>
    private async Task<BudgetHit?> CheckBudgetAsync(
        AutomationAggregate automation, AutomationDocument definition, DateTime scheduledAtUtc, CancellationToken cancellationToken)
    {
        if (automation.MaxRunsPerDay is null && automation.MaxCostPerMonth is null)
            return null;

        var zone = RunTimeZone.Of(definition, await _timeZones.GetAsync(cancellationToken));
        var local = TimeZoneInfo.ConvertTimeFromUtc(scheduledAtUtc, zone).Date;

        if (automation.MaxRunsPerDay is { } maxPerDay)
        {
            var key = local.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            var used = await _unitOfWork.RunRepository.CountForBudgetAsync(
                automation.Id, ScheduleCalculator.ToUtc(local, zone), ScheduleCalculator.ToUtc(local.AddDays(1), zone), cancellationToken);

            if (used + _pendingPerDay.GetValueOrDefault((automation.Id, key)) >= maxPerDay)
                return new BudgetHit(BudgetPeriod.Daily, key);

            _pendingPerDay[(automation.Id, key)] = _pendingPerDay.GetValueOrDefault((automation.Id, key)) + 1;
        }

        if (automation.MaxCostPerMonth is { } maxCost && await UsesApiKeyAsync(cancellationToken))
        {
            var monthStart = new DateTime(local.Year, local.Month, 1);
            var cost = await _unitOfWork.RunRepository.SumCostAsync(
                automation.Id, ScheduleCalculator.ToUtc(monthStart, zone), ScheduleCalculator.ToUtc(monthStart.AddMonths(1), zone), cancellationToken);

            if (cost >= maxCost)
                return new BudgetHit(BudgetPeriod.Monthly, monthStart.ToString("yyyyMM", CultureInfo.InvariantCulture));
        }

        return null;
    }

    private async Task<bool> UsesApiKeyAsync(CancellationToken cancellationToken)
    {
        var status = await _claude.GetStatusAsync(cancellationToken);
        return !status.IsError && status.Value.AccessMode == ClaudeAccessMode.ApiKey;
    }

    private static ErrorOr<AdmissionResult> Fail(ErrorOr<Success> result, Run run, List<Guid> toSignal)
        => result.IsError ? result.Errors : new AdmissionResult(run, toSignal);

    /// <summary>A definição, o número da versão e, só para o teste de um Rascunho, o snapshot que a execução guarda.</summary>
    private async Task<ErrorOr<(AutomationDocument Definition, int Version, string? Snapshot)>> ResolveDefinitionAsync(
        AdmissionRequest request, CancellationToken cancellationToken)
    {
        var automation = request.Automation;

        if (request.RerunOf is { } original)
        {
            var loaded = await _loader.LoadAsync(original, cancellationToken);
            return loaded.IsError ? loaded.Errors : (loaded.Value, original.AutomationVersion, original.DefinitionSnapshotJson);
        }

        if (request.IsTest && automation.Status == AutomationStatus.Draft)
        {
            var document = automation.ToDocument();
            return (document, automation.CurrentVersion, AutomationSnapshots.Serialize(document));
        }

        var current = await _loader.LoadAsync(automation.Id, automation.CurrentVersion, null, cancellationToken);
        return current.IsError ? current.Errors : (current.Value, automation.CurrentVersion, (string?)null);
    }

    private static ErrorOr<Run> CreateRun(AdmissionRequest request, AutomationDocument definition, int version, string? snapshot, DateTime now)
    {
        var automation = request.Automation;
        var scheduledAt = request.ScheduledAtUtc ?? now;

        if (request is { RerunOf: { } original, Resume: { } resume })
        {
            return Run.CreateResumed(
                original, definition, resume.FromStepKey, resume.InstructionOverride, resume.VariableOverrides, automation.Priority, scheduledAt, now);
        }

        if (RunFlow.EntryStep(definition) is not { } entry)
            return RunErrors.NoSteps;

        return Run.Create(
            automation.Id, automation.Name, version, snapshot, request.Trigger, request.IsTest, automation.Priority, scheduledAt,
            request.Variables, entry.Key, RunFlow.WritableWorkspace(entry), now, request.RerunOf?.Id, null, request.OriginRunId, request.TriggerId);
    }
}
