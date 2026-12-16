using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest;

public record RunTestCommand(Guid AutomationId, RunAutomationRequest Request) : IRequest<ErrorOr<RunResponse>>;
