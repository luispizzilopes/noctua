using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.GetAutomation;

public record GetAutomationQuery(Guid Id) : IRequest<ErrorOr<AutomationResponse>>;
