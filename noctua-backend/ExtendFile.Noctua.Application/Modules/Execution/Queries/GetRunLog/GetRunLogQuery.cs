using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunLog;

/// <summary>Eventos do log completo de uma execução, em ordem, paginados (RN-E01).</summary>
public record GetRunLogQuery(Guid RunId, PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<RunLogEntryResponse>>>;
