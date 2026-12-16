using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Queries.GetSettings;

public record GetSettingsQuery : IRequest<ErrorOr<SettingsResponse>>;
