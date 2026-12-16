using ErrorOr;
using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetInstanceStatus;

public class GetInstanceStatusUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IInstanceEnvironment _environment;
    private readonly IClaudeCodeRunner _claudeRunner;
    private readonly QueueStatusProvider _queueStatus;

    public GetInstanceStatusUseCase(
        IUnitOfWork unitOfWork, IInstanceEnvironment environment, IClaudeCodeRunner claudeRunner, QueueStatusProvider queueStatus)
    {
        _queueStatus = queueStatus;
        _unitOfWork = unitOfWork;
        _environment = environment;
        _claudeRunner = claudeRunner;
    }

    public async Task<ErrorOr<InstanceStatusResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        // Falha ao consultar o Claude Code não derruba o status da instância: aparece como "não pronto".
        var claude = await _claudeRunner.GetStatusAsync(cancellationToken);
        var claudeResponse = claude.IsError
            ? new ClaudeCodeStatusResponse(false, null, ClaudeAccessMode.Account, false, claude.FirstError.Description)
            : new ClaudeCodeStatusResponse(
                claude.Value.Installed, claude.Value.Version, claude.Value.AccessMode, claude.Value.Ready, claude.Value.Message);

        return new InstanceStatusResponse(ApplicationVersion.Current, _environment.DataFolder, settings.TimeZoneId, claudeResponse,
            await _queueStatus.GetAsync(cancellationToken));
    }
}
