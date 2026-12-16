using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Secret.Constants;

namespace ExtendFile.Noctua.Application.Modules.Secret.UseCases.GetSecret;

public class GetSecretUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;

    public GetSecretUseCase(IUnitOfWork unitOfWork, ISecretProtector protector)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
    }

    public async Task<ErrorOr<SecretResponse>> ExecuteAsync(string name, CancellationToken cancellationToken = default)
    {
        var secret = await _unitOfWork.SecretRepository.GetByNameAsync(name, cancellationToken);
        if (secret is null)
            return SecretErrors.NotFound;

        return SecretResponse.From(secret, _protector.TryUnprotect(secret.EncryptedValue, out _));
    }
}
