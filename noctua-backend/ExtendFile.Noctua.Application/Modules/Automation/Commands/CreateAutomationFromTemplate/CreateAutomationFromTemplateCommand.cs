using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomationFromTemplate;

public record CreateAutomationFromTemplateCommand(CreateFromTemplateRequest Request) : IRequest<ErrorOr<AutomationResponse>>;
