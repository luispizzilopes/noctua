using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Secret.Requests.UpdateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Secret.Constants;

namespace ExtendFile.Noctua.Application.Modules.Secret.UseCases.UpdateSecret;

public class UpdateSecretUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;
    private readonly IClock _clock;

    public UpdateSecretUseCase(IUnitOfWork unitOfWork, ISecretProtector protector, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
        _clock = clock;
    }

    public async Task<ErrorOr<SecretResponse>> ExecuteAsync(string name, UpdateSecretRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Value is null && request.Description is null)
            return SecretErrors.NothingToUpdate;

        var secret = await _unitOfWork.SecretRepository.GetByNameAsync(name, cancellationToken);
        if (secret is null)
            return SecretErrors.NotFound;

        var now = _clock.UtcNow;
        if (request.Value is not null)
        {
            var replaced = secret.ReplaceValue(_protector.Protect(request.Value), now);
            if (replaced.IsError)
                return replaced.Errors;
        }

        if (request.Description is not null)
        {
            var described = secret.ChangeDescription(request.Description, now);
            if (described.IsError)
                return described.Errors;
        }

        await _unitOfWork.CommitAsync(cancellationToken);

        // Um valor recém-gravado com as chaves atuais está legível; senão, confere o que já estava guardado.
        var readable = request.Value is not null || _protector.TryUnprotect(secret.EncryptedValue, out _);
        return SecretResponse.From(secret, readable);
    }
}
