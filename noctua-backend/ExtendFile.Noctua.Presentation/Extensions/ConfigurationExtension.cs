using System.Net;
using System.Text.Json.Serialization;
using Asp.Versioning;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.CrossCutting.IoC.Application;
using ExtendFile.Noctua.CrossCutting.IoC.Infrastructure;
using ExtendFile.Noctua.Presentation.Hubs;
using ExtendFile.Noctua.Presentation.Settings;
using ExtendFile.Noctua.Presentation.Swagger;

namespace ExtendFile.Noctua.Presentation.Extensions;

public static class ConfigurationExtension
{
    public static void AddConfigurations(this WebApplicationBuilder builder)
    {
        builder.ConfigureLoopbackOnly();

        var services = builder.Services;

        services
            .AddControllers()
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
                options.ReportApiVersions = true;
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerConfiguration();

        services.AddSignalR();
        services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();

        services.AddInfrastructureDependencyInjection(builder.Configuration);
        services.AddApplicationDependencyInjection(builder.Configuration);

        builder.AddCustomLogger();
    }

    /// <summary>
    /// Kestrel ouve somente em 127.0.0.1 (RN-P09). A porta é configurável; o endereço não.
    /// </summary>
    private static void ConfigureLoopbackOnly(this WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection(HostSettings.SectionName).Get<HostSettings>() ?? new HostSettings();

        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, settings.Port);
        });
    }
}
