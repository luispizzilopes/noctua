using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Application.Modules.Settings.UseCases.CallbackSettings;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Settings.Queries.GetCallbackSettings;

public record GetCallbackSettingsQuery : IRequest<ErrorOr<CallbackSettingsResponse>>;

public class GetCallbackSettingsQueryHandler : IRequestHandler<GetCallbackSettingsQuery, ErrorOr<CallbackSettingsResponse>>
{
    private readonly GetCallbackSettingsUseCase _useCase;

    public GetCallbackSettingsQueryHandler(GetCallbackSettingsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<CallbackSettingsResponse>> Handle(GetCallbackSettingsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
