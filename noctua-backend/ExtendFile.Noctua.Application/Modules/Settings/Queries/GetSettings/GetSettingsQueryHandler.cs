using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Application.Modules.Settings.UseCases.GetSettings;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Queries.GetSettings;

public class GetSettingsQueryHandler : IRequestHandler<GetSettingsQuery, ErrorOr<SettingsResponse>>
{
    private readonly GetSettingsUseCase _getSettingsUseCase;

    public GetSettingsQueryHandler(GetSettingsUseCase getSettingsUseCase)
    {
        _getSettingsUseCase = getSettingsUseCase;
    }

    public Task<ErrorOr<SettingsResponse>> Handle(GetSettingsQuery query, CancellationToken cancellationToken)
        => _getSettingsUseCase.ExecuteAsync(cancellationToken);
}
