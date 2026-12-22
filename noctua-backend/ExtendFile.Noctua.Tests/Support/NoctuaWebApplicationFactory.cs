using System.Net.Http.Headers;
using System.Net.Http.Json;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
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
    /// <summary>Host e porta que o HostGuard aceita; os clientes de teste usam este endereço.</summary>
    public const string BaseUrl = "http://127.0.0.1:15000";

    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _token;

    public TempDirectory Home { get; }

    /// <summary>Troca serviços da aplicação neste teste (ex.: verificadores de uso falsos).</summary>
    public Action<IServiceCollection>? ConfigureServices { get; init; }

    /// <summary>Jobs de execução ligados neste teste; por padrão todos desligados e os testes chamam os commands direto.</summary>
    public bool EnableRunWorker { get; init; }
    public bool EnableScheduler { get; init; }
    public bool EnableRecovery { get; init; }
    public bool EnableApprovalExpiration { get; init; }

    /// <summary>Liga o <c>PollDueJob</c> (o tique de 5 s das consultas de polling); os testes o desligam e chamam o command.</summary>
    public bool EnablePollDue { get; init; }

    /// <summary>Liga o <c>CallbackExpiryJob</c> (o tique de 30 s do vencimento do callback); os testes o desligam e chamam o command.</summary>
    public bool EnableCallbackExpiry { get; init; }

    public NoctuaWebApplicationFactory() : this(new TempDirectory()) { }

    internal NoctuaWebApplicationFactory(TempDirectory home)
    {
        Home = home;
        ClientOptions.BaseAddress = new Uri(BaseUrl);
    }

    /// <summary>Faz a configuração inicial uma única vez e devolve o token gerado.</summary>
    public async Task<string> GetTokenAsync()
    {
        await _tokenLock.WaitAsync();
        try
        {
            if (_token is not null)
                return _token;

            using var client = CreateClient();
            var response = await client.PostAsync("/api/v1/instance/setup", content: null);
            response.EnsureSuccessStatusCode();
            _token = (await response.Content.ReadFromJsonAsync<AccessTokenResponse>())!.Token;
            return _token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string? token = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token ?? await GetTokenAsync());
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting(InfrastructureDependencyInjection.HomeConfigurationKey, Home.Path);
        builder.UseSetting("Jobs:RunWorkerEnabled", EnableRunWorker.ToString());
        builder.UseSetting("Jobs:SchedulerEnabled", EnableScheduler.ToString());
        builder.UseSetting("Jobs:RecoveryEnabled", EnableRecovery.ToString());
        builder.UseSetting("Jobs:ApprovalExpirationEnabled", EnableApprovalExpiration.ToString());
        builder.UseSetting("Jobs:PollDueEnabled", EnablePollDue.ToString());
        builder.UseSetting("Jobs:PollDueIntervalSeconds", "1");
        builder.UseSetting("Jobs:CallbackExpiryEnabled", EnableCallbackExpiry.ToString());
        builder.UseSetting("Jobs:NotificationDigestEnabled", "False");
        builder.UseSetting("Jobs:RetentionCleanupEnabled", "False");

        builder.ConfigureTestServices(services =>
        {
            var testAssembly = typeof(NoctuaWebApplicationFactory).Assembly;
            services.AddControllers().AddApplicationPart(testAssembly);
            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(testAssembly));
            services.AddValidatorsFromAssembly(testAssembly);

            // Por padrão não existe `claude` nos testes: nenhum teste de integração pode chamar o CLI real
            // (nem os comandos locais). Quem precisa de um CLI usa o FakeClaude em ConfigureServices.
            services.AddSingleton(new ExtendFile.Noctua.Infrastructure.Services.ClaudeCode.ClaudeCodeSettings
            {
                BinaryPath = Path.Combine(Home.Path, "claude-que-nao-existe"),
                GetEnvironmentVariable = _ => null
            });
            ConfigureServices?.Invoke(services);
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
