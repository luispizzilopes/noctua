using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomations;

public record ListAutomationsQuery(AutomationFilter Filter, PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<AutomationSummaryResponse>>>;
