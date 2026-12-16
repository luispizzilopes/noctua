using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Secret.Requests.CreateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Secret.Constants;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Application.Modules.Secret.UseCases.CreateSecret;

public class CreateSecretUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;
    private readonly IClock _clock;

    public CreateSecretUseCase(IUnitOfWork unitOfWork, ISecretProtector protector, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
        _clock = clock;
    }

    public async Task<ErrorOr<SecretResponse>> ExecuteAsync(CreateSecretRequest request, CancellationToken cancellationToken = default)
    {
        if (await _unitOfWork.SecretRepository.ExistsByNameAsync(request.Name, cancellationToken))
            return SecretErrors.NameInUse;

        // O texto puro some aqui: a partir daqui só existe o valor cifrado.
        var secret = SecretAggregate.Create(request.Name, _protector.Protect(request.Value), request.Description, _clock.UtcNow);
        if (secret.IsError)
            return secret.Errors;

        await _unitOfWork.SecretRepository.AddAsync(secret.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        return SecretResponse.From(secret.Value, readable: true);
    }
}
