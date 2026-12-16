using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.DeleteAutomation;

public record DeleteAutomationCommand(Guid Id, DeleteAutomationRequest Request) : IRequest<ErrorOr<Deleted>>;
