using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.EnqueueDueRuns;

/// <summary>
/// Dispara os gatilhos vencidos das automações Ativas (RN-G01, RN-G05 a RN-G07). Enviado a cada tique do <c>SchedulerJob</c>,
/// depois de acordar as execuções em espera.
/// </summary>
public record EnqueueDueRunsCommand : IRequest<ErrorOr<EnqueueDueRunsResult>>;

/// <param name="Admitted">Execuções criadas (inclusive as puladas pela política de sobreposição).</param>
/// <param name="Missed">Ocorrências perdidas, executadas ou não.</param>
public record EnqueueDueRunsResult(int Admitted, int Missed);
