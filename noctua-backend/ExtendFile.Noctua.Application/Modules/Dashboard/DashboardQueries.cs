using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Dashboard;

public record GetDashboardQuery : IRequest<ErrorOr<DashboardResponse>>;

/// <param name="Days">7 ou 30.</param>
public record GetUsageQuery(int Days, Guid? AutomationId = null) : IRequest<ErrorOr<UsageResponse>>;

public class GetUsageQueryValidator : AbstractValidator<GetUsageQuery>
{
    public GetUsageQueryValidator()
    {
        RuleFor(x => x.Days).Must(d => d is 7 or 30).WithMessage("O período do consumo é de 7 ou 30 dias.");
    }
}

public class DashboardQueryHandlers : IRequestHandler<GetDashboardQuery, ErrorOr<DashboardResponse>>, IRequestHandler<GetUsageQuery, ErrorOr<UsageResponse>>
{
    private const int ListSize = 5;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly QueueStatusProvider _queueStatus;
    private readonly IClaudeCodeRunner _claude;
    private readonly IServiceRegistrationDetector _service;
    private readonly NextOccurrencesService _occurrences;
    private readonly RunDefinitionLoader _definitions;

    public DashboardQueryHandlers(
        IUnitOfWork unitOfWork, IClock clock, IInstanceTimeZoneProvider timeZones, QueueStatusProvider queueStatus,
        IClaudeCodeRunner claude, IServiceRegistrationDetector service, NextOccurrencesService occurrences,
        RunDefinitionLoader definitions)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _timeZones = timeZones;
        _queueStatus = queueStatus;
        _claude = claude;
        _service = service;
        _occurrences = occurrences;
        _definitions = definitions;
    }

    // ---------- tela inicial

    public async Task<ErrorOr<DashboardResponse>> Handle(GetDashboardQuery query, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var since = now.AddHours(-24);
        var runs = await _unitOfWork.RunRepository.ListSinceAsync(since, cancellationToken);

        var finished = runs.Where(r => r.IsFinal && r.FinishedAtUtc >= since).ToList();
        var last24h = finished.GroupBy(r => r.State).OrderBy(g => g.Key).Select(g => new StateCountResponse(g.Key, g.Count())).ToList();

        var waiting = await _unitOfWork.RunRepository.ListByStateAsync(RunState.AwaitingApproval, cancellationToken);
        var approvals = await PendingApprovalsAsync(waiting, cancellationToken);

        var failures = finished.Where(r => !r.IsTest && r.State is RunState.Failed or RunState.CompletedWithFailures)
            .OrderByDescending(r => r.FinishedAtUtc).Take(ListSize)
            .Select(r => new RecentFailureResponse(r.Id, r.AutomationId, r.AutomationName, r.State, r.Reason, r.FinishedAtUtc!.Value)).ToList();

        return new DashboardResponse(
            now, last24h, approvals, failures, await UpcomingAsync(now, cancellationToken),
            await _queueStatus.GetAsync(cancellationToken), await ClaudeAsync(cancellationToken), await AvailabilityAsync(cancellationToken));
    }

    /// <summary>
    /// Aprovações pendentes, as que vencem primeiro no topo, com o nome das etapas e se a liberada tem efeito externo. Lê a versão da
    /// automação que cada execução usa (RN-A09); se ela não puder ser lida, mostra as chaves e deixa o efeito desconhecido.
    /// </summary>
    private async Task<List<PendingApprovalResponse>> PendingApprovalsAsync(IReadOnlyList<Run> waiting, CancellationToken cancellationToken)
    {
        var result = new List<PendingApprovalResponse>();
        foreach (var run in waiting)
        {
            if (run.PendingApproval is not { } approval)
                continue;

            string sourceName = approval.SourceStepKey, nextName = approval.NextStepKey;
            bool? externalEffect = null;

            var definition = await _definitions.LoadAsync(run, cancellationToken);
            if (!definition.IsError)
            {
                sourceName = RunFlow.FindStep(definition.Value, approval.SourceStepKey)?.Name ?? sourceName;
                if (RunFlow.FindStep(definition.Value, approval.NextStepKey) is { } next)
                {
                    nextName = next.Name;
                    externalEffect = ApprovalEffects.HasExternalEffect(next);
                }
            }

            result.Add(new PendingApprovalResponse(
                run.Id, run.AutomationId, run.AutomationName, approval.SourceStepKey, sourceName, approval.NextStepKey, nextName,
                approval.RequestedAtUtc, approval.ExpiresAtUtc, approval.OnExpire, approval.ExtensionCount, approval.MaxExtensions, externalEffect));
        }

        return result.OrderBy(a => a.ExpiresAtUtc).ToList();
    }

    /// <summary>As próximas 5 execuções entre todas as automações ativas, em ordem (RN-G02).</summary>
    private async Task<IReadOnlyList<UpcomingRunResponse>> UpcomingAsync(DateTime now, CancellationToken cancellationToken)
    {
        var zone = await _timeZones.GetAsync(cancellationToken);
        var automations = await _unitOfWork.AutomationRepository.ListActiveScheduledAsync(cancellationToken);

        return automations
            .SelectMany(a => _occurrences.For(a, now, zone, ListSize).Select(o => new UpcomingRunResponse(a.Id, a.Name, o.AtUtc, o.LocalAt, o.TimeZoneId)))
            .OrderBy(o => o.AtUtc).ThenBy(o => o.AutomationName).Take(ListSize).ToList();
    }

    private async Task<ClaudeCodeStatusResponse> ClaudeAsync(CancellationToken cancellationToken)
    {
        var claude = await _claude.GetStatusAsync(cancellationToken);
        return claude.IsError
            ? new ClaudeCodeStatusResponse(false, null, ClaudeAccessMode.Account, false, claude.FirstError.Description)
            : new ClaudeCodeStatusResponse(claude.Value.Installed, claude.Value.Version, claude.Value.AccessMode, claude.Value.Ready, claude.Value.Message);
    }

    private async Task<AvailabilityResponse> AvailabilityAsync(CancellationToken cancellationToken)
    {
        var registration = await _service.DetectAsync(cancellationToken);
        var warning = !registration.Registered && await _unitOfWork.AutomationRepository.AnyActiveAsync(cancellationToken)
            ? "As automações só rodam enquanto o Noctua estiver aberto." : null;
        return new AvailabilityResponse(registration.Registered, registration.Mechanism, registration.Detail, warning);
    }

    // ---------- consumo (RN-L06)

    public async Task<ErrorOr<UsageResponse>> Handle(GetUsageQuery query, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var from = now.AddDays(-query.Days);
        var runs = (await _unitOfWork.RunRepository.ListSinceAsync(from, cancellationToken))
            .Where(r => query.AutomationId is null || r.AutomationId == query.AutomationId).ToList();

        var claude = await _claude.GetStatusAsync(cancellationToken);
        var account = claude.IsError || claude.Value.AccessMode == ClaudeAccessMode.Account;

        var automations = new List<AutomationUsageResponse>();
        foreach (var group in runs.GroupBy(r => r.AutomationId))
        {
            var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(group.Key, cancellationToken);
            var (input, output, cost) = Tokens(group.SelectMany(r => r.StepRuns));
            automations.Add(new AutomationUsageResponse(
                group.Key, group.OrderBy(r => r.CreatedAtUtc).Last().AutomationName, group.Count(),
                group.GroupBy(r => r.State).OrderBy(s => s.Key).Select(s => new StateCountResponse(s.Key, s.Count())).ToList(),
                group.Sum(WallMilliseconds), input, output, cost, CostBudgetIgnored: account && automation?.MaxCostPerMonth is not null));
        }

        var models = runs.SelectMany(r => r.StepRuns).Where(s => s.State != StepRunState.Reused && s.Details?.EffectiveModel is not null)
            .GroupBy(s => s.Details!.EffectiveModel!).OrderBy(g => g.Key)
            .Select(g =>
            {
                var (input, output, cost) = Tokens(g);
                return new ModelUsageResponse(g.Key, g.Count(), g.Sum(s => s.Details!.Usage?.DurationMs ?? 0), input, output, cost,
                    g.Count(s => s.Details!.SwitchedFromModel is not null));
            }).ToList();

        var (totalInput, totalOutput, totalCost) = Tokens(runs.SelectMany(r => r.StepRuns));
        return new UsageResponse(
            query.Days, from, now, new UsageTotalsResponse(runs.Count, runs.Sum(WallMilliseconds), totalInput, totalOutput, totalCost),
            automations.OrderByDescending(a => a.InputTokens + a.OutputTokens).ThenBy(a => a.AutomationName).ToList(), models);
    }

    private static long WallMilliseconds(Run run)
        => run.StartedAtUtc is { } start && run.FinishedAtUtc is { } end ? (long)(end - start).TotalMilliseconds : 0;

    /// <summary>Tokens somados e o custo estimado, que só existe com chave de API: sem nenhum custo informado, fica nulo.</summary>
    private static (long Input, long Output, decimal? Cost) Tokens(IEnumerable<Domain.Modules.Execution.Entities.StepRun> steps)
    {
        var usages = steps.Select(s => s.Details?.Usage).Where(u => u is not null).Select(u => u!).ToList();
        return (usages.Sum(u => u.InputTokens), usages.Sum(u => u.OutputTokens),
            usages.Any(u => u.CostUsd is not null) ? usages.Sum(u => u.CostUsd ?? 0m) : null);
    }
}
