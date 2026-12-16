using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.UpdateAutomation;

public record UpdateAutomationCommand(Guid Id, AutomationDocument Document) : IRequest<ErrorOr<AutomationResponse>>;
