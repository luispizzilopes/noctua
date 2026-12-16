using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;

namespace ExtendFile.Noctua.Application.Modules.Portability.UseCases.ResolvePendency;

public class ResolvePendencyUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly IPathResolver _pathResolver;
    private readonly IClock _clock;

    public ResolvePendencyUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, IPathResolver pathResolver, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _pathResolver = pathResolver;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(
        Guid automationId, Guid pendencyId, ResolvePendencyRequest request, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var pendency = automation.Pendencies.FirstOrDefault(p => p.Id == pendencyId);
        if (pendency is null)
            return AutomationErrors.PendencyNotFound;

        var before = AutomationSnapshots.Serialize(automation.ToDocument());
        var now = _clock.UtcNow;

        ErrorOr<Success> resolved;
        if (pendency.Kind == PendencyKind.Workspace)
        {
            if (request.WorkspaceId is not { } workspaceId)
                return Error.Validation("workspaceId", "Informe o espaço de trabalho que resolve a pendência.");

            var workspace = await _unitOfWork.WorkspaceRepository.GetByIdAsync(workspaceId, cancellationToken);
            var info = workspace is null ? null : new WorkspaceInfo(workspace.Name, workspace.Path, workspace.Kind, _pathResolver.IsAccessible(workspace.Path));
            resolved = automation.ResolveWorkspacePendency(pendencyId, workspaceId, info, now);
        }
        else
        {
            // Só a existência: o valor do segredo nunca passa por aqui.
            var exists = await _unitOfWork.SecretRepository.ExistsByNameAsync(pendency.Key, cancellationToken);
            resolved = automation.ResolveSecretPendency(pendencyId, exists, now);
        }

        if (resolved.IsError)
            return resolved.Errors;

        // Usar o espaço escolhido muda a definição: em automação já ativada alguma vez, isso gera versão (RN-A08).
        var after = AutomationSnapshots.Serialize(automation.ToDocument());
        if (automation.EverActivated && after != before)
            await _unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion(after, now), cancellationToken);

        await _unitOfWork.CommitAsync(cancellationToken);

        var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
        return AutomationResponse.From(automation, automation.GetActivationProblems(context));
    }
}
