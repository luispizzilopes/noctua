using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Infrastructure.Services.Secrets;

public class SecretMaskerFactory : ISecretMaskerFactory
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;

    public SecretMaskerFactory(IUnitOfWork unitOfWork, ISecretProtector protector)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
    }

    public async Task<ISecretMasker> CreateAsync(CancellationToken cancellationToken = default)
    {
        var secrets = await _unitOfWork.SecretRepository.GetAllAsync(cancellationToken);

        var values = new List<string>(secrets.Count);
        foreach (var secret in secrets)
        {
            if (_protector.TryUnprotect(secret.EncryptedValue, out var plaintext))
                values.Add(plaintext);
        }

        return new SecretMasker(values);
    }
}
