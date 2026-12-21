using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstalledTools;

public record GetInstalledToolsQuery : IRequest<ErrorOr<InstalledToolsResponse>>;
