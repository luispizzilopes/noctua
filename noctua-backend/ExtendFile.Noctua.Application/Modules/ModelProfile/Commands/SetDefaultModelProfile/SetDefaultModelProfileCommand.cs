using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.SetDefaultModelProfile;

public record SetDefaultModelProfileCommand(Guid Id) : IRequest<ErrorOr<ModelProfileResponse>>;
