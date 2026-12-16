using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.SetDefaultModelProfile;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.SetDefaultModelProfile;

public class SetDefaultModelProfileCommandHandler : IRequestHandler<SetDefaultModelProfileCommand, ErrorOr<ModelProfileResponse>>
{
    private readonly SetDefaultModelProfileUseCase _useCase;

    public SetDefaultModelProfileCommandHandler(SetDefaultModelProfileUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ModelProfileResponse>> Handle(SetDefaultModelProfileCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
