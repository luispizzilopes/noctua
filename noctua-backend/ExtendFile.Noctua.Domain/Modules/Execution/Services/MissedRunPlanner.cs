using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <param name="ToFire">Horários previstos que viram execução, em ordem cronológica.</param>
/// <param name="Missed">Quantas ocorrências foram perdidas (mais de 2 minutos de atraso), disparem ou não.</param>
/// <param name="FiredOnTime">Alguma ocorrência foi disparada dentro da tolerância.</param>
public sealed record TickPlan(IReadOnlyList<DateTime> ToFire, int Missed, bool FiredOnTime);

/// <summary>
/// Decide o que fazer com as ocorrências vencidas num tick: as que estão dentro da tolerância de 2 minutos disparam normalmente;
/// as mais atrasadas foram perdidas (máquina desligada) e passam pela política da automação (RN-G05): ignorar, executar uma vez
/// (a mais recente) ou executar todas (até 10, as mais recentes).
/// </summary>
public static class MissedRunPlanner
{
    public const int RunAllLimit = 10;

    public static TickPlan Plan(IReadOnlyList<DateTime> occurrences, DateTime nowUtc, MissedRunPolicy policy)
    {
        var onTime = occurrences.Where(at => nowUtc - at <= Run.DelayTolerance).ToList();
        var late = occurrences.Where(at => nowUtc - at > Run.DelayTolerance).ToList();

        IEnumerable<DateTime> recovered = policy switch
        {
            MissedRunPolicy.RunOnce => late.TakeLast(1),
            MissedRunPolicy.RunAll => late.TakeLast(RunAllLimit),
            _ => []
        };

        return new TickPlan(recovered.Concat(onTime).Order().ToList(), late.Count, onTime.Count > 0);
    }
}
