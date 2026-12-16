using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Infrastructure.Logger;
using ExtendFile.Noctua.Infrastructure.Settings;
using Serilog;
using Serilog.Events;

namespace ExtendFile.Noctua.Presentation.Extensions;

public static class LoggerExtension
{
    public static void AddCustomLogger(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, configuration) =>
        {
            var paths = services.GetRequiredService<NoctuaPaths>();

            configuration
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File(
                    Path.Combine(paths.Logs, "noctua-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30);

            if (context.HostingEnvironment.IsDevelopment())
                configuration.MinimumLevel.Debug();
        });

        builder.Services.AddSingleton<ILoggerManager>(sp => new LoggerManager(sp.GetRequiredService<Serilog.ILogger>()));
    }
}
