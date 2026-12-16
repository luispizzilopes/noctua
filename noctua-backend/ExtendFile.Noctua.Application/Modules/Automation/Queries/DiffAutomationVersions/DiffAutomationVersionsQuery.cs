using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.DiffAutomationVersions;

public record DiffAutomationVersionsQuery(Guid Id, int From, int To) : IRequest<ErrorOr<IReadOnlyList<DiffEntry>>>;
