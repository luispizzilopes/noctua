using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstalledTools;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstalledTools;

public class GetInstalledToolsQueryHandler : IRequestHandler<GetInstalledToolsQuery, ErrorOr<InstalledToolsResponse>>
{
    private readonly GetInstalledToolsUseCase _useCase;

    public GetInstalledToolsQueryHandler(GetInstalledToolsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<InstalledToolsResponse>> Handle(GetInstalledToolsQuery request, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
