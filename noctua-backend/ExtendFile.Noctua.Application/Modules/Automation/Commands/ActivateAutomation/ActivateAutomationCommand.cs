using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.ActivateAutomation;

public record ActivateAutomationCommand(Guid Id) : IRequest<ErrorOr<AutomationResponse>>;
