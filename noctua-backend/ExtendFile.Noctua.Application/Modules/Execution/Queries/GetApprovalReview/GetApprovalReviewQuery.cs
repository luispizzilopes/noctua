using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetApprovalReview;

public record GetApprovalReviewQuery(Guid RunId) : IRequest<ErrorOr<ApprovalReviewResponse>>;
