using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetGitProfile;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetGitProfile;

public class GetGitProfileQueryHandler : IRequestHandler<GetGitProfileQuery, ErrorOr<GitProfileResponse>>
{
    private readonly GetGitProfileUseCase _useCase;

    public GetGitProfileQueryHandler(GetGitProfileUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<GitProfileResponse>> Handle(GetGitProfileQuery request, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
