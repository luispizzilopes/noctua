using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

/// <param name="RerunOf">Execução final que está sendo repetida: usa a mesma versão e referencia a original (RN-E08).</param>
/// <param name="FromFailedStep">Na reexecução, recomeça da etapa em que parou, reaproveitando as saídas anteriores.</param>
/// <param name="OriginRunId">Gatilho encadeado: a execução da automação de origem.</param>
/// <param name="TriggerId">O gatilho que disparou a execução (agendado ou encadeado).</param>
public sealed record AdmissionRequest(
    AutomationAggregate Automation, TriggerKind Trigger, bool IsTest, DateTime? ScheduledAtUtc = null,
    IReadOnlyDictionary<string, string>? Variables = null, Run? RerunOf = null, bool FromFailedStep = false,
    Guid? OriginRunId = null, Guid? TriggerId = null);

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

    public RunAdmissionService(IUnitOfWork unitOfWork, IClock clock, RunDefinitionLoader loader, RunCancellationService cancellation)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _loader = loader;
        _cancellation = cancellation;
    }

    public async Task<ErrorOr<AdmissionResult>> AdmitAsync(AdmissionRequest request, CancellationToken cancellationToken = default)
    {
        var automation = request.Automation;
        var now = _clock.UtcNow;

        var source = await ResolveDefinitionAsync(request, cancellationToken);
        if (source.IsError)
            return source.Errors;
        var (definition, version, snapshot) = source.Value;

        var entry = ResolveEntryStep(request, definition);
        if (entry.IsError)
            return entry.Errors;

        var run = Run.Create(
            automation.Id, automation.Name, version, snapshot, request.Trigger, request.IsTest, automation.Priority,
            request.ScheduledAtUtc ?? now, request.Variables, entry.Value.Key, RunFlow.WritableWorkspace(entry.Value), now,
            request.RerunOf?.Id, request.FromFailedStep ? entry.Value.Key : null, request.OriginRunId, request.TriggerId);

        if (request.RerunOf is not null && request.FromFailedStep)
        {
            var reused = run.ReuseOutputsFrom(request.RerunOf, now);
            if (reused.IsError)
                return reused.Errors;
        }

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

        return Fail(run.Queue(now), run, toSignal);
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

    private static ErrorOr<StepDocument> ResolveEntryStep(AdmissionRequest request, AutomationDocument definition)
    {
        if (request.RerunOf is { } original && request.FromFailedStep)
        {
            if (original.NextStepKey is not { } key)
                return RunErrors.NothingToResume;

            return RunFlow.FindStep(definition, key) is { } step ? step : RunErrors.StepMissing(key);
        }

        return RunFlow.EntryStep(definition) is { } entry ? entry : RunErrors.NoSteps;
    }
}
