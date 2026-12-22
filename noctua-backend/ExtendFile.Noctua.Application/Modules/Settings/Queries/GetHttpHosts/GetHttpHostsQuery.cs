using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Application.Modules.Settings.UseCases.GetHttpHosts;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Queries.GetHttpHosts;

public record GetHttpHostsQuery : IRequest<ErrorOr<HttpHostsResponse>>;

public class GetHttpHostsQueryHandler : IRequestHandler<GetHttpHostsQuery, ErrorOr<HttpHostsResponse>>
{
    private readonly GetHttpHostsUseCase _useCase;

    public GetHttpHostsQueryHandler(GetHttpHostsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<HttpHostsResponse>> Handle(GetHttpHostsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
