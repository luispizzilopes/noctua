using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.GetModelProfile;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.GetModelProfile;

public class GetModelProfileQueryHandler : IRequestHandler<GetModelProfileQuery, ErrorOr<ModelProfileResponse>>
{
    private readonly GetModelProfileUseCase _useCase;

    public GetModelProfileQueryHandler(GetModelProfileUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ModelProfileResponse>> Handle(GetModelProfileQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Id, cancellationToken);
}
