using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.CancelRun;

public record CancelRunCommand(Guid RunId) : IRequest<ErrorOr<RunResponse>>;
