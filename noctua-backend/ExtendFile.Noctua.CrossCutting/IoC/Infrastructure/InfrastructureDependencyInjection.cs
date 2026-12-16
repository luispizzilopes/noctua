using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Interceptor;
using ExtendFile.Noctua.Infrastructure.Services.Clock;
using ExtendFile.Noctua.Infrastructure.Services.Security;
using ExtendFile.Noctua.Infrastructure.Services.Settings;
using ExtendFile.Noctua.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.CrossCutting.IoC.Infrastructure;

public static class InfrastructureDependencyInjection
{
    public const string HomeConfigurationKey = "Noctua:Home";

    public static void AddInfrastructureDependencyInjection(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Resolvido sob demanda para respeitar configurações aplicadas depois do registro (ex.: testes).
        services.AddSingleton(provider =>
            NoctuaPaths.Resolve(provider.GetRequiredService<IConfiguration>()[HomeConfigurationKey]));

        services.AddSingleton<IInstanceEnvironment>(provider => provider.GetRequiredService<NoctuaPaths>());
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IAccessTokenGenerator, AccessTokenGenerator>();

        services.AddMemoryCache();
        services.AddSingleton<InstanceSettingsCache>();
        services.AddSingleton<IInstanceSettingsCache>(provider => provider.GetRequiredService<InstanceSettingsCache>());

        services.AddScoped<DomainEventsBuffer>();
        services.AddScoped<DomainEventsPublishInterceptor>();
        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseSqlite(DatabaseInitializer.BuildConnectionString(provider.GetRequiredService<NoctuaPaths>().Database))
            .AddInterceptors(provider.GetRequiredService<DomainEventsPublishInterceptor>()));

        services.AddScoped<IUnitOfWork, ExtendFile.Noctua.Infrastructure.UnitOfWork.UnitOfWork>();
    }
}
