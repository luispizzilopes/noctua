using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateSettings;

public record UpdateSettingsCommand(UpdateSettingsRequest Request) : IRequest<ErrorOr<SettingsResponse>>;
