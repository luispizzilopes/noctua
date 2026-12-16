using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstanceStatus;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceStatus;

public class GetInstanceStatusQueryHandler : IRequestHandler<GetInstanceStatusQuery, ErrorOr<InstanceStatusResponse>>
{
    private readonly GetInstanceStatusUseCase _getInstanceStatusUseCase;

    public GetInstanceStatusQueryHandler(GetInstanceStatusUseCase getInstanceStatusUseCase)
    {
        _getInstanceStatusUseCase = getInstanceStatusUseCase;
    }

    public Task<ErrorOr<InstanceStatusResponse>> Handle(GetInstanceStatusQuery query, CancellationToken cancellationToken)
        => _getInstanceStatusUseCase.ExecuteAsync(cancellationToken);
}
