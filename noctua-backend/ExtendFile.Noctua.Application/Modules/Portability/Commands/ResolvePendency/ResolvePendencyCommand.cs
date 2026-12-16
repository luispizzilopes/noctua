using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Commands.ResolvePendency;

public record ResolvePendencyCommand(Guid AutomationId, Guid PendencyId, ResolvePendencyRequest Request) : IRequest<ErrorOr<AutomationResponse>>;
