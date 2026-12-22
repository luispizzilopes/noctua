using ExtendFile.Noctua.BackgroundJobs;
using ExtendFile.Noctua.BackgroundJobs.Execution;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.CrossCutting.IoC.BackgroundJobs;

public static class BackgroundJobsDependencyInjection
{
    public static void AddBackgroundJobsDependencyInjection(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = new BackgroundJobsSettings();
        configuration.GetSection(BackgroundJobsSettings.SectionName).Bind(settings);
        services.AddSingleton(settings);

        // A ordem de registro é a ordem de início: a recuperação termina antes de o worker consumir a fila.
        if (settings.RecoveryEnabled)
            services.AddHostedService<StartupRecoveryJob>();
        if (settings.RunWorkerEnabled)
            services.AddHostedService<RunWorkerJob>();
        if (settings.SchedulerEnabled)
            services.AddHostedService<SchedulerJob>();
        if (settings.ApprovalExpirationEnabled)
            services.AddHostedService<ApprovalExpirationJob>();
        if (settings.PollDueEnabled)
            services.AddHostedService<PollDueJob>();
        if (settings.CallbackExpiryEnabled)
            services.AddHostedService<CallbackExpiryJob>();
        if (settings.NotificationDigestEnabled)
            services.AddHostedService<NotificationDigestJob>();
        if (settings.RetentionCleanupEnabled)
            services.AddHostedService<RetentionCleanupJob>();
    }
}
