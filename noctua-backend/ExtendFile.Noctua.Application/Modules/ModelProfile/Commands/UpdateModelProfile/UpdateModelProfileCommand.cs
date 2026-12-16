using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.UpdateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.UpdateModelProfile;

public record UpdateModelProfileCommand(Guid Id, UpdateModelProfileRequest Request) : IRequest<ErrorOr<ModelProfileResponse>>;
