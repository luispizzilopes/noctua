using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.ListRuns;

public record ListRunsQuery(RunFilter Filter, PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<RunSummaryResponse>>>;
