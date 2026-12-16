using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.RestoreAutomationVersion;

public record RestoreAutomationVersionCommand(Guid Id, int Number) : IRequest<ErrorOr<AutomationResponse>>;
