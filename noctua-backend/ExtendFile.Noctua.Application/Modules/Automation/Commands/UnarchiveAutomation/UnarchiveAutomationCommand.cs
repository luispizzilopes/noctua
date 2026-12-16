using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.UnarchiveAutomation;

public record UnarchiveAutomationCommand(Guid Id) : IRequest<ErrorOr<AutomationResponse>>;
