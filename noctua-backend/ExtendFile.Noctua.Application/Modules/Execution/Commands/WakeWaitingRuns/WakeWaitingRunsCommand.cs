using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns;

/// <summary>Devolve à fila as execuções Aguardando cujo horário de retomada já passou.</summary>
public record WakeWaitingRunsCommand : IRequest<ErrorOr<int>>;
