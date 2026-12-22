using System.Net;
using System.Text.Json.Serialization;
using Asp.Versioning;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.CrossCutting.IoC.Application;
using ExtendFile.Noctua.CrossCutting.IoC.BackgroundJobs;
using ExtendFile.Noctua.CrossCutting.IoC.Infrastructure;
using ExtendFile.Noctua.Presentation.Auth;
using ExtendFile.Noctua.Presentation.Hubs;
using ExtendFile.Noctua.Presentation.Serialization;
using ExtendFile.Noctua.Presentation.Settings;
using ExtendFile.Noctua.Presentation.Swagger;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Authorization;

namespace ExtendFile.Noctua.Presentation.Extensions;

public static class ConfigurationExtension
{
    public static void AddConfigurations(this WebApplicationBuilder builder)
    {
        builder.ConfigureLoopbackOnly();

        var services = builder.Services;

        services.Configure<HostSettings>(builder.Configuration.GetSection(HostSettings.SectionName));

        // O callback (RN-H36): o endereço local da instância e o limitador de chamadas da rota pública.
        services.AddSingleton<ExtendFile.Noctua.Domain.Interfaces.Services.ILocalEndpoint>(provider =>
            new ExtendFile.Noctua.Presentation.Callbacks.LocalEndpoint(
                provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<HostSettings>>().Value.Port));
        services.AddSingleton<ExtendFile.Noctua.Presentation.Callbacks.CallbackRateLimiter>();

        // Toda rota da API exige o token local; as exceções usam [AllowAnonymous] de forma explícita.
        // Não há CORS: sem AddCors/UseCors nenhuma resposta libera outra origem (RN-P09).
        services
            .AddControllers(options =>
            {
                options.Filters.Add(new AuthorizeFilter());

                // A validação é explícita (CommandValidator e agregados, com o caminho do campo). Sem isto o MVC
                // recusaria com outro formato qualquer string não anulável ausente, como em rascunhos incompletos.
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
            })
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                options.JsonSerializerOptions.Converters.Add(new TimeOnlyJsonConverter());
            });

        services
            .AddAuthentication(LocalTokenAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, LocalTokenAuthenticationHandler>(LocalTokenAuthenticationHandler.SchemeName, null);
        services.AddAuthorization();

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

        // Os eventos do hub levam enums como texto ("RunFailed", "High"), como a API REST.
        services.AddSignalR().AddJsonProtocol(options =>
            options.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
        services.AddSingleton<HubConnectionTracker>();
        services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();

        services.AddInfrastructureDependencyInjection(builder.Configuration);
        services.AddApplicationDependencyInjection(builder.Configuration);
        services.AddBackgroundJobsDependencyInjection(builder.Configuration);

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
