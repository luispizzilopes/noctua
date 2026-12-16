using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Secret.Constants;

namespace ExtendFile.Noctua.Infrastructure.Services.Secrets;

public class SecretResolver : ISecretResolver
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;

    public SecretResolver(IUnitOfWork unitOfWork, ISecretProtector protector)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
    }

    public async Task<ErrorOr<IReadOnlyDictionary<string, string>>> ResolveAsync(
        IEnumerable<string> names,
        CancellationToken cancellationToken = default)
    {
        var wanted = names.Distinct(StringComparer.Ordinal).ToList();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (wanted.Count == 0)
            return values;

        var stored = (await _unitOfWork.SecretRepository.GetByNamesAsync(wanted, cancellationToken))
            .ToDictionary(secret => secret.Name, StringComparer.Ordinal);

        var errors = new List<Error>();
        foreach (var name in wanted)
        {
            if (!stored.TryGetValue(name, out var secret))
                errors.Add(SecretErrors.ReferenceNotFound(name));
            else if (!_protector.TryUnprotect(secret.EncryptedValue, out var plaintext))
                errors.Add(SecretErrors.Unreadable(name));
            else
                values[name] = plaintext;
        }

        if (errors.Count > 0)
            return errors;

        IReadOnlyDictionary<string, string> result = values;
        return ErrorOrFactory.From(result);
    }
}
