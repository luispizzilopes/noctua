using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Secret.Constants;

namespace ExtendFile.Noctua.Application.Modules.Secret.UseCases.DeleteSecret;

public class DeleteSecretUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretUsageChecker _usageChecker;

    public DeleteSecretUseCase(IUnitOfWork unitOfWork, ISecretUsageChecker usageChecker)
    {
        _unitOfWork = unitOfWork;
        _usageChecker = usageChecker;
    }

    public async Task<ErrorOr<Deleted>> ExecuteAsync(string name, CancellationToken cancellationToken = default)
    {
        var secret = await _unitOfWork.SecretRepository.GetByNameAsync(name, cancellationToken);
        if (secret is null)
            return SecretErrors.NotFound;

        var automations = await _usageChecker.GetActiveAutomationNamesAsync(name, cancellationToken);
        if (automations.Count > 0)
            return SecretErrors.InUse(automations);

        _unitOfWork.SecretRepository.Remove(secret);
        await _unitOfWork.CommitAsync(cancellationToken);

        return Result.Deleted;
    }
}
