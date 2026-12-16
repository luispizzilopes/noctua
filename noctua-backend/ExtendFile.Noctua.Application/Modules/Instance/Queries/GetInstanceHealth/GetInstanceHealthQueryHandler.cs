using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstanceHealth;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceHealth;

public class GetInstanceHealthQueryHandler : IRequestHandler<GetInstanceHealthQuery, ErrorOr<InstanceHealthResponse>>
{
    private readonly GetInstanceHealthUseCase _getInstanceHealthUseCase;

    public GetInstanceHealthQueryHandler(GetInstanceHealthUseCase getInstanceHealthUseCase)
    {
        _getInstanceHealthUseCase = getInstanceHealthUseCase;
    }

    public Task<ErrorOr<InstanceHealthResponse>> Handle(GetInstanceHealthQuery query, CancellationToken cancellationToken)
        => _getInstanceHealthUseCase.ExecuteAsync(cancellationToken);
}
