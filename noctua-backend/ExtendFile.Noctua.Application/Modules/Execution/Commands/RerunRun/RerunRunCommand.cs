using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RerunRun;

public record RerunRunCommand(Guid RunId, RerunRequest Request) : IRequest<ErrorOr<RunResponse>>;
