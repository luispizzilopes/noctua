using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.UpdateModelProfile;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.UpdateModelProfile;

public class UpdateModelProfileCommandHandler : IRequestHandler<UpdateModelProfileCommand, ErrorOr<ModelProfileResponse>>
{
    private readonly UpdateModelProfileUseCase _useCase;

    public UpdateModelProfileCommandHandler(UpdateModelProfileUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ModelProfileResponse>> Handle(UpdateModelProfileCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, command.Request, cancellationToken);
}
