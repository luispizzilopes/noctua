using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.AdvanceRun;

/// <summary>Executa o próximo passo da execução (uma etapa) e devolve a execução à fila, à espera ou a um estado final.</summary>
public record AdvanceRunCommand(Guid RunId) : IRequest<ErrorOr<Success>>;
