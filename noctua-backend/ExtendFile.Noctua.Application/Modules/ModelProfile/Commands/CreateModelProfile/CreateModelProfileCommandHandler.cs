using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.CreateModelProfile;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.CreateModelProfile;

public class CreateModelProfileCommandHandler : IRequestHandler<CreateModelProfileCommand, ErrorOr<ModelProfileResponse>>
{
    private readonly CreateModelProfileUseCase _useCase;

    public CreateModelProfileCommandHandler(CreateModelProfileUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ModelProfileResponse>> Handle(CreateModelProfileCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
