using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <param name="NowUtc">Quando a etapa terminou: base dos atrasos e dos horários de início (RN-S07).</param>
/// <param name="TimeZone">Fuso da automação, para interpretar "começar às HH:mm".</param>
/// <param name="FromStepKey">Etapa de cujas saídas se decide; nulo = a última passagem da execução.</param>
/// <param name="StepRunId">Passagem cujas avaliações valem; nulo = a última.</param>
public sealed record NextStepContext(DateTime NowUtc, TimeZoneInfo TimeZone, string? FromStepKey = null, Guid? StepRunId = null);

/// <summary>Decide o próximo passo depois de uma etapa, olhando o grafo da versão e as condições já avaliadas (RN-S14, RN-S15).</summary>
public interface INextStepResolver
{
    NextAction Resolve(AutomationDocument definition, Run run, NextStepContext context);
}
