using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.DeleteModelProfile;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.DeleteModelProfile;

public class DeleteModelProfileCommandHandler : IRequestHandler<DeleteModelProfileCommand, ErrorOr<Deleted>>
{
    private readonly DeleteModelProfileUseCase _useCase;

    public DeleteModelProfileCommandHandler(DeleteModelProfileUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteModelProfileCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
