using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetQueueStatus;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetQueueStatus;

public class GetQueueStatusQueryHandler : IRequestHandler<GetQueueStatusQuery, ErrorOr<QueueStatusResponse>>
{
    private readonly GetQueueStatusUseCase _useCase;

    public GetQueueStatusQueryHandler(GetQueueStatusUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<QueueStatusResponse>> Handle(GetQueueStatusQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
