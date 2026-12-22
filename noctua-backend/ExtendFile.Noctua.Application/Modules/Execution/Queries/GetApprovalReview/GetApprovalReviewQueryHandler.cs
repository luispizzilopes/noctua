using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetApprovalReview;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetApprovalReview;

public class GetApprovalReviewQueryHandler : IRequestHandler<GetApprovalReviewQuery, ErrorOr<ApprovalReviewResponse>>
{
    private readonly GetApprovalReviewUseCase _useCase;

    public GetApprovalReviewQueryHandler(GetApprovalReviewUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ApprovalReviewResponse>> Handle(GetApprovalReviewQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.RunId, cancellationToken);
}
