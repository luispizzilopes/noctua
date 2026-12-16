using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.ListModelProfiles;

public class ListModelProfilesUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public ListModelProfilesUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PaginedResult<ModelProfileResponse>>> ExecuteAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var page = await _unitOfWork.ModelProfileRepository.ListAsync(pagination, cancellationToken);
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        return new PaginedResult<ModelProfileResponse>
        {
            Items = page.Items.Select(p => ModelProfileResponse.From(p, settings.DefaultModelProfileId == p.Id)).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
