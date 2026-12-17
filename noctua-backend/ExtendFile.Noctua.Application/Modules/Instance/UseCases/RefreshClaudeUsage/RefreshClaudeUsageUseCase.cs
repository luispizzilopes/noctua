using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetClaudeUsage;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Services;

namespace ExtendFile.Noctua.Application.Modules.Instance.UseCases.RefreshClaudeUsage;

/// <summary>
/// Atualiza o uso do plano com uma chamada mínima ao Claude Code (a mesma do teste de modelo), que gasta uma fração
/// ínfima do uso. Só roda quando a pessoa pede; o Noctua nunca consulta o plano em segundo plano nem lê credenciais.
/// </summary>
public class RefreshClaudeUsageUseCase : IUseCase
{
    private const string FallbackModel = "sonnet";

    private readonly IClaudeCodeRunner _claude;
    private readonly IUnitOfWork _unitOfWork;
    private readonly GetClaudeUsageUseCase _usage;

    public RefreshClaudeUsageUseCase(IClaudeCodeRunner claude, IUnitOfWork unitOfWork, GetClaudeUsageUseCase usage)
    {
        _claude = claude;
        _unitOfWork = unitOfWork;
        _usage = usage;
    }

    public async Task<ErrorOr<ClaudeUsageResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var status = await _claude.GetStatusAsync(cancellationToken);
        if (status.IsError)
            return AssistantErrors.ClaudeUnavailable(status.FirstError.Description);
        if (!status.Value.Ready)
            return AssistantErrors.ClaudeUnavailable(status.Value.Message);

        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var profile = settings.DefaultModelProfileId is { } id
            ? await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken)
            : null;
        var resolved = ModelProfileResolver.Resolve(null, null, profile);

        // O resultado do teste não interessa: o evento de limites passa pelo runner e é guardado no caminho.
        await _claude.TestModelAsync(resolved.IsError ? FallbackModel : resolved.Value.Model, cancellationToken);

        return await _usage.ExecuteAsync(cancellationToken);
    }
}
