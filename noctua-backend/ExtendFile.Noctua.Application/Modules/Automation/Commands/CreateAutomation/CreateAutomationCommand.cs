using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomation;

public record CreateAutomationCommand(AutomationDocument Document) : IRequest<ErrorOr<AutomationResponse>>;
