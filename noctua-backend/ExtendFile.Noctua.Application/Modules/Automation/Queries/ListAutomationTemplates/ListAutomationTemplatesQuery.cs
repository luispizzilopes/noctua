using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomationTemplates;

public record ListAutomationTemplatesQuery() : IRequest<ErrorOr<IReadOnlyList<AutomationTemplateResponse>>>;
