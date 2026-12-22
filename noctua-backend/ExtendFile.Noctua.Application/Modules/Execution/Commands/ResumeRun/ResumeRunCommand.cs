using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumeRun;

public record ResumeRunCommand(Guid RunId, ResumeRequest Request) : IRequest<ErrorOr<RunResponse>>;
