using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetPublicInstanceStatus;

public record GetPublicInstanceStatusQuery : IRequest<ErrorOr<PublicInstanceStatusResponse>>;
