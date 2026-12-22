using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Organization.Queries;

/// <summary>As etiquetas cadastradas com a quantidade de automações de cada uma, por nome (RN-A20); serve também ao autocomplete.</summary>
public record ListTagsQuery : IRequest<ErrorOr<IReadOnlyList<TagResponse>>>;

public class ListTagsQueryHandler : IRequestHandler<ListTagsQuery, ErrorOr<IReadOnlyList<TagResponse>>>
{
    private readonly IUnitOfWork _unitOfWork;

    public ListTagsQueryHandler(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<IReadOnlyList<TagResponse>>> Handle(ListTagsQuery query, CancellationToken cancellationToken)
        => (await _unitOfWork.TagRepository.ListWithUsageAsync(cancellationToken)).Select(TagResponse.From).ToList();
}
