using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.ArchiveAutomation;

public record ArchiveAutomationCommand(Guid Id) : IRequest<ErrorOr<AutomationResponse>>;
