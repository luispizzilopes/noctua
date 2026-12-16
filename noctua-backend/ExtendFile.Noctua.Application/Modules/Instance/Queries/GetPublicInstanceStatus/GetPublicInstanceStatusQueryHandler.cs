using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetPublicInstanceStatus;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetPublicInstanceStatus;

public class GetPublicInstanceStatusQueryHandler : IRequestHandler<GetPublicInstanceStatusQuery, ErrorOr<PublicInstanceStatusResponse>>
{
    private readonly GetPublicInstanceStatusUseCase _getPublicInstanceStatusUseCase;

    public GetPublicInstanceStatusQueryHandler(GetPublicInstanceStatusUseCase getPublicInstanceStatusUseCase)
    {
        _getPublicInstanceStatusUseCase = getPublicInstanceStatusUseCase;
    }

    public Task<ErrorOr<PublicInstanceStatusResponse>> Handle(GetPublicInstanceStatusQuery query, CancellationToken cancellationToken)
        => _getPublicInstanceStatusUseCase.ExecuteAsync(cancellationToken);
}
