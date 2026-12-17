using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.EnqueueDueRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.EnqueueDueRuns;

/// <summary>
/// Um tique do agendador: para cada gatilho de automação Ativa olha o que venceu em (última avaliação, agora], dispara o que
/// está dentro da tolerância, aplica a política de execuções perdidas ao resto e avança a última avaliação <b>na mesma
/// transação</b> da admissão, então um tique repetido ou um reinício nunca dispara duas vezes a mesma ocorrência (RN-G01).
/// </summary>
public class EnqueueDueRunsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly RunAdmissionService _admission;
    private readonly RunCancellationService _cancellation;

    public EnqueueDueRunsUseCase(
        IUnitOfWork unitOfWork, IClock clock, IInstanceTimeZoneProvider timeZones, RunAdmissionService admission,
        RunCancellationService cancellation)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _timeZones = timeZones;
        _admission = admission;
        _cancellation = cancellation;
    }

    public async Task<ErrorOr<EnqueueDueRunsResult>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var instanceZone = await _timeZones.GetAsync(cancellationToken);
        var automations = await _unitOfWork.AutomationRepository.ListActiveScheduledAsync(cancellationToken);

        int admitted = 0, missedTotal = 0;
        var toSignal = new List<Guid>();
        var changed = false;

        foreach (var automation in automations)
        {
            // Gatilho criado com a automação já Ativa ainda não tem relógio: começa agora, sem "perdidas" do passado.
            changed |= automation.StartTriggerClocks(now);

            foreach (var trigger in automation.Triggers.Where(t => TriggerSchedule.IsScheduled(t) && !t.Disabled))
            {
                var after = trigger.LastEvaluatedAtUtc!.Value;
                if (after >= now)
                    continue;

                var occurrences = TriggerSchedule.Between(trigger, instanceZone, after, now).ToList();
                var plan = MissedRunPlanner.Plan(occurrences, now, automation.MissedRunPolicy);

                var fired = 0;
                foreach (var scheduledAt in plan.ToFire)
                {
                    var admission = await _admission.AdmitAsync(
                        new AdmissionRequest(automation, TriggerKind.Schedule, IsTest: false, ScheduledAtUtc: scheduledAt, TriggerId: trigger.Id),
                        cancellationToken);
                    if (admission.IsError)
                        continue;

                    toSignal.AddRange(admission.Value.RunsToSignal);
                    fired++;
                }

                automation.RecordTriggerTick(trigger.Id, now, occurrences.Count, fired, plan.Missed, plan.FiredOnTime, now);
                admitted += fired;
                missedTotal += plan.Missed;
                changed = true;
            }
        }

        if (changed)
            await _unitOfWork.CommitAsync(cancellationToken);

        _cancellation.Signal(toSignal);
        return new EnqueueDueRunsResult(admitted, missedTotal);
    }
}
