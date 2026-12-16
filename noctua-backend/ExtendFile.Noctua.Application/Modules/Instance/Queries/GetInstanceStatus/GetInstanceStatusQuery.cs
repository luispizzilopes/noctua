using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceStatus;

public record GetInstanceStatusQuery : IRequest<ErrorOr<InstanceStatusResponse>>;
