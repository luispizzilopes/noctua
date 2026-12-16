using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Application.Modules.Settings.UseCases.UpdateSettings;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateSettings;

public class UpdateSettingsCommandHandler : IRequestHandler<UpdateSettingsCommand, ErrorOr<SettingsResponse>>
{
    private readonly UpdateSettingsUseCase _updateSettingsUseCase;

    public UpdateSettingsCommandHandler(UpdateSettingsUseCase updateSettingsUseCase)
    {
        _updateSettingsUseCase = updateSettingsUseCase;
    }

    public Task<ErrorOr<SettingsResponse>> Handle(UpdateSettingsCommand command, CancellationToken cancellationToken)
        => _updateSettingsUseCase.ExecuteAsync(command.Request, cancellationToken);
}
