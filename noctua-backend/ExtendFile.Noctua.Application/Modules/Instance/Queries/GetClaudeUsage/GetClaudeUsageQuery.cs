using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetClaudeUsage;

public record GetClaudeUsageQuery : IRequest<ErrorOr<ClaudeUsageResponse>>;
