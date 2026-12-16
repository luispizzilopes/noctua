using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.ResumeAutomation;

public record ResumeAutomationCommand(Guid Id) : IRequest<ErrorOr<AutomationResponse>>;
