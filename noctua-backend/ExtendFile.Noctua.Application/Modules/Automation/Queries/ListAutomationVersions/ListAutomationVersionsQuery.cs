using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomationVersions;

public record ListAutomationVersionsQuery(Guid Id) : IRequest<ErrorOr<IReadOnlyList<AutomationVersionResponse>>>;
