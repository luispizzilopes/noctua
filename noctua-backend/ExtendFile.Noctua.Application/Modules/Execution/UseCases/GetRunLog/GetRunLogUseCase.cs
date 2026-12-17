using System.Text.Json;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetRunLog;

public class GetRunLogUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRunLogStore _store;

    public GetRunLogUseCase(IUnitOfWork unitOfWork, IRunLogStore store)
    {
        _unitOfWork = unitOfWork;
        _store = store;
    }

    public async Task<ErrorOr<PaginedResult<RunLogEntryResponse>>> ExecuteAsync(
        Guid runId, PaginationParams pagination, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;
        if (run.LogPurgedAtUtc is not null)
            return RunErrors.LogExpired;   // a retenção apagou o log; o resultado e os resumos continuam (RN-E11)

        var page = await _store.ReadAsync(runId, pagination.Skip, pagination.FinalSize, cancellationToken);
        return new PaginedResult<RunLogEntryResponse>
        {
            Items = page.Entries
                .Select(e => new RunLogEntryResponse(e.TimestampUtc, e.StepRunId, e.Attempt, e.Type, JsonDocument.Parse(e.PayloadJson).RootElement))
                .ToList(),
            TotalCount = page.Total,
            Page = pagination.FinalPage,
            PageSize = pagination.FinalSize
        };
    }
}
