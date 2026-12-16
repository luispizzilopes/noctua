using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.ResolvePendency;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Portability.Commands.ResolvePendency;

public class ResolvePendencyCommandHandler : IRequestHandler<ResolvePendencyCommand, ErrorOr<AutomationResponse>>
{
    private readonly ResolvePendencyUseCase _useCase;

    public ResolvePendencyCommandHandler(ResolvePendencyUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(ResolvePendencyCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.AutomationId, command.PendencyId, command.Request, cancellationToken);
}
