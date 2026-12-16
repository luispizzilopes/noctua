using ExtendFile.Noctua.CrossCutting.IoC.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// Sobe a aplicação real (TestServer) com SQLite em arquivo numa pasta de dados temporária.
/// Inclui os controllers e handlers de teste deste assembly.
/// </summary>
public class NoctuaWebApplicationFactory : WebApplicationFactory<Program>
{
    public TempDirectory Home { get; }

    public NoctuaWebApplicationFactory() : this(new TempDirectory()) { }

    internal NoctuaWebApplicationFactory(TempDirectory home)
    {
        Home = home;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting(InfrastructureDependencyInjection.HomeConfigurationKey, Home.Path);

        builder.ConfigureTestServices(services =>
        {
            var testAssembly = typeof(NoctuaWebApplicationFactory).Assembly;
            services.AddControllers().AddApplicationPart(testAssembly);
            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(testAssembly));
            services.AddValidatorsFromAssembly(testAssembly);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            SqliteConnection.ClearAllPools();
            Home.Dispose();
        }
    }
}
