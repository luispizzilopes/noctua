using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RecoverInterruptedRuns;

/// <summary>Ao iniciar (RN-L08): trata as execuções que estavam rodando e reconstrói a fila a partir do banco.</summary>
public record RecoverInterruptedRunsCommand : IRequest<ErrorOr<int>>;
