using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetRun;

public class GetRunUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;

    public GetRunUseCase(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(id, cancellationToken);
        return run is null ? RunErrors.NotFound : RunResponse.From(run);
    }
}
