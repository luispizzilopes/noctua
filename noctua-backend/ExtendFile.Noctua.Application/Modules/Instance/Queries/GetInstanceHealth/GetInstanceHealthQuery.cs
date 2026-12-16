using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceHealth;

public record GetInstanceHealthQuery : IRequest<ErrorOr<InstanceHealthResponse>>;
