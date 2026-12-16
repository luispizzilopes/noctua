using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetQueueStatus;

public record GetQueueStatusQuery : IRequest<ErrorOr<QueueStatusResponse>>;
