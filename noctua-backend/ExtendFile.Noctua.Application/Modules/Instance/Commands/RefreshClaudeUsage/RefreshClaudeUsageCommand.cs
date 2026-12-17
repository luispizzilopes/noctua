using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.RefreshClaudeUsage;

public record RefreshClaudeUsageCommand : IRequest<ErrorOr<ClaudeUsageResponse>>;
