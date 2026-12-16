using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetPublicInstanceStatus;

public class GetPublicInstanceStatusUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetPublicInstanceStatusUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<PublicInstanceStatusResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
        => new PublicInstanceStatusResponse(await _unitOfWork.AccessTokenRepository.ExistsActiveAsync(cancellationToken));
}
