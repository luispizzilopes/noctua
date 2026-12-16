using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.ListModelProfiles;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.ListModelProfiles;

public class ListModelProfilesQueryHandler : IRequestHandler<ListModelProfilesQuery, ErrorOr<PaginedResult<ModelProfileResponse>>>
{
    private readonly ListModelProfilesUseCase _useCase;

    public ListModelProfilesQueryHandler(ListModelProfilesUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<ModelProfileResponse>>> Handle(ListModelProfilesQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Pagination, cancellationToken);
}
