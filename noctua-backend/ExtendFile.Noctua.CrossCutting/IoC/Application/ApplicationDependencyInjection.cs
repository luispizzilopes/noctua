using ExtendFile.Noctua.Application.Behaviors;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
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
        services.AddScoped<AutomationContextFactory>();
        services.AddScoped<RunDefinitionLoader>();
        services.AddScoped<RunAdmissionService>();
        services.AddScoped<RunCancellationService>();
        services.AddScoped<QueueStatusProvider>();
        services.AddScoped<PortabilityExporter>();
        services.AddScoped<PortabilityImporter>();
    }
}
