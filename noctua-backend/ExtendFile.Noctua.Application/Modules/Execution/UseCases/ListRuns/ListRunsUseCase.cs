using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.ListRuns;

public class ListRunsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListRunsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PaginedResult<RunSummaryResponse>>> ExecuteAsync(
        RunFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var page = await _unitOfWork.RunRepository.ListAsync(filter, pagination, cancellationToken);

        return new PaginedResult<RunSummaryResponse>
        {
            Items = page.Items.Select(RunSummaryResponse.From).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
