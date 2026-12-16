using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.CreateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.CreateModelProfile;

public record CreateModelProfileCommand(CreateModelProfileRequest Request) : IRequest<ErrorOr<ModelProfileResponse>>;
