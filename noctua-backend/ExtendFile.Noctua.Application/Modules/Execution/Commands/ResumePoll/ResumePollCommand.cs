using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumePoll;

/// <summary>
/// Devolve à fila a espera de consulta de uma execução (RN-H23). Enviado pelo <c>PollDueJob</c> quando a consulta vence, e pelo
/// usuário em "Consultar agora" (<paramref name="Manual"/>, RN-H25); duas chamadas ao mesmo tempo resultam em uma consulta só.
/// </summary>
public record ResumePollCommand(Guid RunId, bool Manual = false, Guid? StepRunId = null) : IRequest<ErrorOr<Success>>;

/// <summary>Retoma, uma a uma, as esperas de polling que já venceram. Disparado pelo <c>PollDueJob</c> a cada 5 s.</summary>
public record ResumeDuePollsCommand : IRequest<ErrorOr<int>>;
