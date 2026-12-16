using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.DuplicateAutomation;

public record DuplicateAutomationCommand(Guid Id) : IRequest<ErrorOr<AutomationResponse>>;
