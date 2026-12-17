using ErrorOr;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.ValidateAssistantPath;

public class ValidateAssistantPathCommandHandler : IRequestHandler<ValidateAssistantPathCommand, ErrorOr<PathFactsResponse>>
{
    private readonly ValidateAssistantPathUseCase _useCase;

    public ValidateAssistantPathCommandHandler(ValidateAssistantPathUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PathFactsResponse>> Handle(ValidateAssistantPathCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
