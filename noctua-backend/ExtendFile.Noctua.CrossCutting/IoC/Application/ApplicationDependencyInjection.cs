using ExtendFile.Noctua.Application.Behaviors;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;
using ExtendFile.Noctua.Application.Modules.Email.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Conditions;
using ExtendFile.Noctua.Application.Modules.Execution.Delivery;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Application.Modules.Notification.Services;
using ExtendFile.Noctua.Application.Modules.Organization.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Tasks;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Application.Modules.Portability.Services;
using ExtendFile.Noctua.Application.Modules.Workspace.Services;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.CrossCutting.IoC.Application;

public static class ApplicationDependencyInjection
{
    public static void AddApplicationDependencyInjection(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var applicationAssembly = typeof(ValidationBehavior<,>).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(applicationAssembly);
            cfg.LicenseKey = configuration["MediatR:LicenseKey"];
        });

        // A ordem de registro é a ordem de execução: validação → log → retry de concorrência.
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(RetryOnConcurrencyBehavior<,>));

        services.AddValidatorsFromAssembly(applicationAssembly);
        services.AddUseCasesDependencyInjection();
        services.AddScoped<WorkspacePathInspector>();
        services.AddScoped<TagResolver>();
        services.AddScoped<AutomationVersioning>();
        services.AddScoped<AutomationContextFactory>();
        services.AddScoped<RunDefinitionLoader>();
        services.AddStepExecutionPipeline();
        services.AddConditionEvaluation();
        services.AddTaskDelivery();
        services.AddScoped<NotificationPublisher>();
        services.AddScoped<EmailDispatcher>();
        services.AddScoped<NextOccurrencesService>();
        services.AddScoped<RunAdmissionService>();
        services.AddScoped<RunCancellationService>();
        services.AddScoped<QueueStatusProvider>();
        services.AddScoped<PortabilityExporter>();
        services.AddScoped<PortabilityImporter>();
        services.AddScoped<AssistantPathService>();
        services.AddScoped<AssistantEditService>();
    }

    /// <summary>A ordem de registro é a ordem dos passos de uma etapa.</summary>
    private static void AddStepExecutionPipeline(this IServiceCollection services)
    {
        services.AddScoped<ClaudeStepRunner>();
        // O e-mail vem antes de tudo: encerra a etapa do tipo E-mail sem modelo, espaço nem Claude.
        services.AddScoped<IStepPipelineStep, SendEmailStep>();
        services.AddScoped<IStepPipelineStep, SendHttpStep>();
        services.AddScoped<IStepPipelineStep, PollHttpStep>();
        services.AddScoped<IStepPipelineStep, AwaitCallbackStep>();
        services.AddScoped<HttpRequestBuilder>();
        services.AddScoped<IStepPipelineStep, ResolveModelProfileStep>();
        services.AddScoped<IStepPipelineStep, PrepareWorkspaceStep>();
        services.AddScoped<IStepPipelineStep, RenderInstructionStep>();
        services.AddScoped<IStepPipelineStep, ResolvePermissionsStep>();
        services.AddScoped<IStepPipelineStep, InvokeClaudeStep>();
        services.AddScoped<IStepPipelineStep, ValidateOutputStep>();
        services.AddScoped<IStepPipelineStep, CollectArtifactsStep>();
        services.AddScoped<IStepExecutor, StepExecutionPipeline>();
    }

    private static void AddConditionEvaluation(this IServiceCollection services)
    {
        services.AddScoped<IConditionEvaluator, StatusConditionEvaluator>();
        services.AddScoped<IConditionEvaluator, FieldConditionEvaluator>();
        services.AddScoped<IConditionEvaluator, NaturalLanguageConditionEvaluator>();
        services.AddScoped<ConditionEvaluationService>();
    }

    private static void AddTaskDelivery(this IServiceCollection services)
    {
        services.AddScoped<ITaskCreationStrategy, PerRunStrategy>();
        services.AddScoped<ITaskCreationStrategy, PerStepStrategy>();
        services.AddScoped<ITaskCreationStrategy, PerItemStrategy>();
        services.AddScoped<ITaskCreationStrategy, OnlyOnExceptionsStrategy>();
        services.AddScoped<ITaskDestination, KanbanDestination>();
        services.AddScoped<ITaskDestination, TodoDestination>();
        services.AddScoped<TaskDeliveryService>();
        services.AddScoped<TaskLookup>();
    }
}
