using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ApproveStep;

public record ApproveStepCommand(Guid RunId, ApproveRequest Request) : IRequest<ErrorOr<RunResponse>>;
