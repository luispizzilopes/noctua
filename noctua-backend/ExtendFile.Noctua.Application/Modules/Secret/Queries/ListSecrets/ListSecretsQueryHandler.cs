using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.Application.Modules.Secret.UseCases.ListSecrets;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Queries.ListSecrets;

public class ListSecretsQueryHandler : IRequestHandler<ListSecretsQuery, ErrorOr<PaginedResult<SecretResponse>>>
{
    private readonly ListSecretsUseCase _listSecretsUseCase;

    public ListSecretsQueryHandler(ListSecretsUseCase listSecretsUseCase)
    {
        _listSecretsUseCase = listSecretsUseCase;
    }

    public Task<ErrorOr<PaginedResult<SecretResponse>>> Handle(ListSecretsQuery query, CancellationToken cancellationToken)
        => _listSecretsUseCase.ExecuteAsync(query.Pagination, cancellationToken);
}
