using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.ListAutomations;

public class ListAutomationsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListAutomationsUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PaginedResult<AutomationSummaryResponse>>> ExecuteAsync(AutomationFilter filter, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var page = await _unitOfWork.AutomationRepository.ListAsync(filter, pagination, cancellationToken);

        return new PaginedResult<AutomationSummaryResponse>
        {
            Items = page.Items.Select(AutomationSummaryResponse.From).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
