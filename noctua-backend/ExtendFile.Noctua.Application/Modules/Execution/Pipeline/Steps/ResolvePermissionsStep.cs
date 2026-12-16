using ExtendFile.Noctua.Domain.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;

/// <summary>Traduz as permissões da etapa nas ferramentas liberadas e negadas (RN-P01 a RN-P03).</summary>
public sealed class ResolvePermissionsStep : IStepPipelineStep
{
    public Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
    {
        context.Tools = PermissionToolMapper.Map(context.Permissions);
        context.Log.Add("permissions", new
        {
            unrestricted = context.Request.Step.Unrestricted,
            allowed = context.Tools.Allowed,
            denied = context.Tools.Denied,
            mcp = context.Tools.McpServers
        });
        return Task.FromResult<StepOutcome?>(null);
    }
}
