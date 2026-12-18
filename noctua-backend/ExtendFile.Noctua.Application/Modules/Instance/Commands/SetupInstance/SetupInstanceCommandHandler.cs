using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.SetupInstance;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.SetupInstance;

public class SetupInstanceCommandHandler : IRequestHandler<SetupInstanceCommand, ErrorOr<AccessTokenResponse>>
{
    private readonly SetupInstanceUseCase _setupInstanceUseCase;

    public SetupInstanceCommandHandler(SetupInstanceUseCase setupInstanceUseCase)
    {
        _setupInstanceUseCase = setupInstanceUseCase;
    }

    public Task<ErrorOr<AccessTokenResponse>> Handle(SetupInstanceCommand command, CancellationToken cancellationToken)
        => _setupInstanceUseCase.ExecuteAsync(command.JoinExisting, cancellationToken);
}
