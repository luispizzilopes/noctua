using System.Globalization;
using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Delivery;
using ExtendFile.Noctua.Application.Modules.Notification.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Notification.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Domain.Modules.Settings.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Notification.Commands;

/// <summary>
/// Gera, uma única vez cada, o resumo do fim do horário de silêncio (RN-N08) e o resumo diário (RN-N12). Enviado a cada minuto pelo
/// <c>NotificationDigestJob</c>; o assunto (<c>quiet:...</c>, <c>daily:...</c>) de cada resumo é o registro de que já foi gerado.
/// </summary>
public record BuildDigestCommand : IRequest<ErrorOr<BuildDigestResult>>;

public record BuildDigestResult(bool QuietSummaryCreated, bool DailySummaryCreated);

public class BuildDigestCommandHandler : IRequestHandler<BuildDigestCommand, ErrorOr<BuildDigestResult>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly NotificationPublisher _publisher;
    private readonly IReadOnlyDictionary<DestinationKind, ITaskDestination> _destinations;

    public BuildDigestCommandHandler(
        IUnitOfWork unitOfWork, IClock clock, IInstanceTimeZoneProvider timeZones, NotificationPublisher publisher,
        IEnumerable<ITaskDestination> destinations)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _timeZones = timeZones;
        _publisher = publisher;
        _destinations = destinations.ToDictionary(d => d.Kind);
    }

    public async Task<ErrorOr<BuildDigestResult>> Handle(BuildDigestCommand command, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var zone = await _timeZones.GetAsync(cancellationToken);
        var local = TimeZoneInfo.ConvertTimeFromUtc(now, zone);
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        var quiet = await BuildQuietSummaryAsync(settings, zone, local, cancellationToken);
        var daily = await BuildDailySummaryAsync(settings, zone, local, now, cancellationToken);
        return new BuildDigestResult(quiet, daily);
    }

    // ---------- fim do silêncio (RN-N08)

    private async Task<bool> BuildQuietSummaryAsync(
        Domain.Modules.Settings.ValueObjects.InstanceSettingsSnapshot settings, TimeZoneInfo zone, DateTime local, CancellationToken cancellationToken)
    {
        var quiet = settings.QuietHours;
        if (!quiet.Enabled || quiet.Contains(TimeOnly.FromDateTime(local)))
            return false;   // desligado, ou o período ainda não acabou

        // O fim mais recente que já passou, e o início do mesmo período (que pode ter começado na véspera).
        var end = local.Date + quiet.End.ToTimeSpan();
        if (end > local)
            end = end.AddDays(-1);
        var length = quiet.Start < quiet.End
            ? quiet.End.ToTimeSpan() - quiet.Start.ToTimeSpan()
            : TimeSpan.FromHours(24) - (quiet.Start.ToTimeSpan() - quiet.End.ToTimeSpan());
        var start = end - length;

        var subject = $"quiet:{end:yyyyMMddHHmm}";
        if (await _unitOfWork.NotificationRepository.AnyBySubjectAsync(subject, cancellationToken))
            return false;

        var arrived = await _unitOfWork.NotificationRepository.ListCreatedBetweenAsync(
            ScheduleCalculator.ToUtc(start, zone), ScheduleCalculator.ToUtc(end, zone), cancellationToken);
        if (arrived.Count == 0)
            return false;

        var parts = arrived.GroupBy(n => n.Type).OrderBy(g => g.Key)
            .Select(g => $"{g.Sum(n => n.Count)} {Label(g.Key)}");
        var message = $"Durante o silêncio ({quiet.Start:HH\\:mm}–{quiet.End:HH\\:mm}) chegaram {arrived.Sum(n => n.Count)} aviso(s): {string.Join(", ", parts)}.";

        await _publisher.PublishAsync(new NotificationDraft(
            NotificationType.QuietSummary, "Resumo do horário de silêncio", message, null, null, null, subject), cancellationToken);
        return true;
    }

    // ---------- resumo diário (RN-N12)

    private async Task<bool> BuildDailySummaryAsync(
        Domain.Modules.Settings.ValueObjects.InstanceSettingsSnapshot settings, TimeZoneInfo zone, DateTime local, DateTime now, CancellationToken cancellationToken)
    {
        var digest = settings.DailyDigest;
        if (!digest.Enabled || TimeOnly.FromDateTime(local) < digest.Time)
            return false;

        var subject = $"daily:{local:yyyyMMdd}";
        if (await _unitOfWork.NotificationRepository.AnyBySubjectAsync(subject, cancellationToken))
            return false;

        var runs = (await _unitOfWork.RunRepository.ListFinishedSinceAsync(now.AddHours(-24), cancellationToken)).Where(r => !r.IsTest).ToList();
        var results = runs.Select(r => RunResultAssembler.Assemble(r, now)).ToList();

        var byState = runs.GroupBy(r => r.State).OrderBy(g => g.Key).Select(g => $"{g.Count()} {StateLabel(g.Key)}").ToList();
        var pullRequests = results.SelectMany(r => r.Artifacts).Where(a => a.Kind == Domain.Modules.Execution.ValueObjects.ResultArtifactKind.PullRequest).Select(a => a.Target).Distinct().Count();
        var pending = await _unitOfWork.RunRepository.CountByStateAsync(RunState.AwaitingApproval, cancellationToken);
        var tokens = results.Sum(r => (r.Usage?.InputTokens ?? 0) + (r.Usage?.OutputTokens ?? 0));
        var cost = results.Any(r => r.Usage?.CostUsd is not null) ? results.Sum(r => r.Usage?.CostUsd ?? 0) : (decimal?)null;

        var lines = new List<string>
        {
            runs.Count == 0 ? "Nenhuma execução terminou nas últimas 24 h." : $"Execuções nas últimas 24 h: {string.Join(", ", byState)}.",
            $"PRs abertos: {pullRequests}.",
            $"Aprovações pendentes: {pending}.",
            $"Consumo: {tokens.ToString("N0", CultureInfo.GetCultureInfo("pt-BR"))} tokens{(cost is { } usd ? $", US$ {usd.ToString("0.00", CultureInfo.InvariantCulture)}" : "")}."
        };
        var message = string.Join('\n', lines);
        var title = $"Resumo diário — {local:dd/MM}";

        // A tarefa vem antes da notificação: se ela falhar, a notificação (que marca o dia como feito) não sai e o próximo tique tenta de novo.
        await TryDeliverAsTaskAsync(settings, title, message, now, cancellationToken);

        await _publisher.PublishAsync(new NotificationDraft(
            NotificationType.DailySummary, title, message, null, null, null, subject), cancellationToken);
        return true;
    }

    private async Task TryDeliverAsTaskAsync(
        Domain.Modules.Settings.ValueObjects.InstanceSettingsSnapshot settings, string title, string message, DateTime now, CancellationToken cancellationToken)
    {
        var digest = settings.DailyDigest;
        if (digest.DestinationKind is not { } kind || digest.DestinationId is not { } destinationId)
            return;

        var destination = _destinations[kind == DigestDestinationKind.Board ? DestinationKind.Board : DestinationKind.TodoList];
        if (!await destination.ExistsAsync(destinationId, cancellationToken))
            return;   // o destino sumiu: o resumo continua na central

        var content = TaskContent.CreateManual(title, message, ["resumo"], now, []);
        if (content.IsError)
            return;

        await destination.CreateAsync(destinationId, content.Value, TaskDedup.KeyFor(title, []), null, now, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
    }

    private static string Label(NotificationType type) => type switch
    {
        NotificationType.ApprovalPending => "aprovação(ões) pendente(s)",
        NotificationType.RunFailed => "falha(s)",
        NotificationType.AutomationSuspended => "suspensão(ões)",
        NotificationType.UsageLimitReached => "limite(s) de uso",
        NotificationType.ActionBlocked => "ação(ões) bloqueada(s)",
        NotificationType.ModelUnavailable => "troca(s) de modelo",
        NotificationType.MissedRuns => "perda(s) de horário",
        NotificationType.PullRequestOpened => "PR(s) aberto(s)",
        NotificationType.ApprovalExpiring => "aprovação(ões) expirando",
        NotificationType.CallbackExpiring => "callback(s) expirando ou vencido(s)",
        NotificationType.RunCompleted => "conclusão(ões)",
        NotificationType.RunCompletedWithoutAction => "conclusão(ões) sem ação",
        NotificationType.BudgetReached => "orçamento(s) atingido(s)",
        _ => type.ToString()
    };

    private static string StateLabel(RunState state) => state switch
    {
        RunState.Completed => "concluída(s)",
        RunState.CompletedWithoutAction => "sem ação",
        RunState.CompletedWithFailures => "com falhas",
        RunState.Failed => "falhou/falharam",
        RunState.Rejected => "rejeitada(s)",
        RunState.Expired => "expirada(s)",
        RunState.Cancelled => "cancelada(s)",
        RunState.Skipped => "pulada(s)",
        _ => state.ToString()
    };
}
