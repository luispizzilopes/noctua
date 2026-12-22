using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateCallbackSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Application.Modules.Settings.UseCases.CallbackSettings;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateCallbackSettings;

public record UpdateCallbackSettingsCommand(UpdateCallbackSettingsRequest Request) : IRequest<ErrorOr<CallbackSettingsResponse>>;

public class UpdateCallbackSettingsCommandValidator : AbstractValidator<UpdateCallbackSettingsCommand>
{
    public UpdateCallbackSettingsCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Envie as configurações do callback.");
    }
}

public class UpdateCallbackSettingsCommandHandler : IRequestHandler<UpdateCallbackSettingsCommand, ErrorOr<CallbackSettingsResponse>>
{
    private readonly UpdateCallbackSettingsUseCase _useCase;

    public UpdateCallbackSettingsCommandHandler(UpdateCallbackSettingsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<CallbackSettingsResponse>> Handle(UpdateCallbackSettingsCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
