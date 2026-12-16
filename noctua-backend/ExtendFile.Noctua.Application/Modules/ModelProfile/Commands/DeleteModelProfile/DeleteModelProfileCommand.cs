using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.DeleteModelProfile;

public record DeleteModelProfileCommand(Guid Id) : IRequest<ErrorOr<Deleted>>;
