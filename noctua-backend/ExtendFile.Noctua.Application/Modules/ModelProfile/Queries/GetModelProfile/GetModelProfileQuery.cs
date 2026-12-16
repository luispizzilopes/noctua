using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.GetModelProfile;

public record GetModelProfileQuery(Guid Id) : IRequest<ErrorOr<ModelProfileResponse>>;
