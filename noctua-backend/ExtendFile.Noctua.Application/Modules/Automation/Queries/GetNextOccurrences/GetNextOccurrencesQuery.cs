using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.GetNextOccurrences;

public record GetNextOccurrencesQuery(Guid AutomationId) : IRequest<ErrorOr<NextOccurrencesResponse>>;
