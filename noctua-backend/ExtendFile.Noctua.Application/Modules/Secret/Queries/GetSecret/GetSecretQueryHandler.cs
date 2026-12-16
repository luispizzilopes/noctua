using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.Application.Modules.Secret.UseCases.GetSecret;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Queries.GetSecret;

public class GetSecretQueryHandler : IRequestHandler<GetSecretQuery, ErrorOr<SecretResponse>>
{
    private readonly GetSecretUseCase _getSecretUseCase;

    public GetSecretQueryHandler(GetSecretUseCase getSecretUseCase)
    {
        _getSecretUseCase = getSecretUseCase;
    }

    public Task<ErrorOr<SecretResponse>> Handle(GetSecretQuery query, CancellationToken cancellationToken)
        => _getSecretUseCase.ExecuteAsync(query.Name, cancellationToken);
}
