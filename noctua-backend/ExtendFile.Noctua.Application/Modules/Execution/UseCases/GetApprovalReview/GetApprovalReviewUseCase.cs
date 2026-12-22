using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetApprovalReview;

/// <summary>
/// Monta o resumo de efeitos da aprovação pendente a partir da versão da automação que a execução usa (RN-A09). Nada é
/// persistido: o resumo sempre reflete a definição daquela versão (RN-S29).
/// </summary>
public class GetApprovalReviewUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly RunDefinitionLoader _definitionLoader;

    public GetApprovalReviewUseCase(IUnitOfWork unitOfWork, RunDefinitionLoader definitionLoader)
    {
        _unitOfWork = unitOfWork;
        _definitionLoader = definitionLoader;
    }

    public async Task<ErrorOr<ApprovalReviewResponse>> ExecuteAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;
        if (run.PendingApproval is not { } approval)
            return RunErrors.NotAwaitingApproval;

        var definition = await _definitionLoader.LoadAsync(run, cancellationToken);
        if (definition.IsError)
            return definition.Errors;

        var step = RunFlow.FindStep(definition.Value, approval.NextStepKey);
        if (step is null)
            return RunErrors.StepMissing(approval.NextStepKey);

        var permissions = step.Permissions ?? ActionTypeCatalog.Get(step.ActionType).Permissions;

        ReviewWorkspaceResponse? workspace = null;
        if (step.WorkspaceId is { } workspaceId && await _unitOfWork.WorkspaceRepository.GetByIdAsync(workspaceId, cancellationToken) is { } found)
            workspace = new ReviewWorkspaceResponse(found.Id, found.Name, found.Path);

        return new ApprovalReviewResponse(
            run.Id, approval.Id, approval.SourceStepKey, step.Key, step.Name, step.ActionType, step.Unrestricted, step.Repeat is not null,
            ApprovalPolicy.HasExternalEffect(step.ActionType, permissions, step.Unrestricted),
            new ReviewPermissionsResponse(permissions.ReadFiles, permissions.WriteFiles, permissions.DeleteFiles, permissions.WebAccess,
                permissions.AllowedSites, permissions.AllowedCommands, permissions.AllowedMcpServers, permissions.PushCode),
            workspace, approval.ExpiresAtUtc, approval.OnExpire, approval.ExtensionCount, approval.MaxExtensions);
    }
}
