using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetGitProfile;

public record GetGitProfileQuery : IRequest<ErrorOr<GitProfileResponse>>;
