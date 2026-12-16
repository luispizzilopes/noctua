using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunConcurrencyLimit;

/// <summary>O limite de execuções simultâneas vigente (RN-L01); o worker consulta a cada volta para aplicar mudanças sem reiniciar.</summary>
public record GetRunConcurrencyLimitQuery : IRequest<ErrorOr<int>>;
