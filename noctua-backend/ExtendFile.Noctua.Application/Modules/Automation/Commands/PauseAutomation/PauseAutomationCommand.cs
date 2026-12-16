using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.PauseAutomation;

public record PauseAutomationCommand(Guid Id) : IRequest<ErrorOr<AutomationResponse>>;
