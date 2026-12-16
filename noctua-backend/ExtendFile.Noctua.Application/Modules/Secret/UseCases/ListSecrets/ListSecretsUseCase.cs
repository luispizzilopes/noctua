using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Secret.UseCases.ListSecrets;

public class ListSecretsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;

    public ListSecretsUseCase(IUnitOfWork unitOfWork, ISecretProtector protector)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
    }

    public async Task<ErrorOr<PaginedResult<SecretResponse>>> ExecuteAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var page = await _unitOfWork.SecretRepository.ListAsync(pagination, cancellationToken);

        // Decifrar só para saber se é legível; o valor nunca sai desta linha.
        return new PaginedResult<SecretResponse>
        {
            Items = page.Items.Select(s => SecretResponse.From(s, _protector.TryUnprotect(s.EncryptedValue, out _))).ToList(),
            TotalCount = page.TotalCount,
            Page = page.Page,
            PageSize = page.PageSize
        };
    }
}
