using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Interceptor;
using ExtendFile.Noctua.Domain.Modules.Workspace.Services;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Infrastructure.Services.Email;
using ExtendFile.Noctua.Infrastructure.Services.Execution;
using ExtendFile.Noctua.Infrastructure.Services.Clock;
using ExtendFile.Noctua.Infrastructure.Services.Git;
using ExtendFile.Noctua.Infrastructure.Services.Http;
using ExtendFile.Noctua.Infrastructure.Services.Paths;
using ExtendFile.Noctua.Infrastructure.Services.Secrets;
using ExtendFile.Noctua.Infrastructure.Services.Security;
using ExtendFile.Noctua.Infrastructure.Services.Settings;
using ExtendFile.Noctua.Infrastructure.Services.Usage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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

        services.AddWorkspaceServices(configuration);
        services.AddSecretServices();
        services.AddClaudeCodeServices(configuration);
        services.AddExecutionServices();
    }

    private static void AddExecutionServices(this IServiceCollection services)
    {
        // Estado de execução em memória: um só por processo, compartilhado pelo worker e pelos commands.
        services.AddSingleton<IRunQueue, ChannelRunQueue>();
        services.AddSingleton<IWorkspaceLock, InMemoryWorkspaceLock>();
        services.AddSingleton<IRunCancellationRegistry, RunCancellationRegistry>();
        services.AddSingleton<INextStepResolver, NextStepResolver>();
        services.AddSingleton<IRunScratch, RunScratch>();
        // Destino decidido na conexão (RN-H10): o cliente é singleton e consulta o guarda a cada endereço resolvido.
        services.AddSingleton<IDestinationGuard, DestinationGuard>();
        services.AddSingleton<IHttpStepClient, HttpStepClient>();
        services.AddSingleton<IRunLogStore, FileRunLogStore>();
        services.AddSingleton<IServiceRegistrationDetector>(_ => new ExtendFile.Noctua.Infrastructure.Services.Notifications.ServiceRegistrationDetector());
        services.AddSingleton<IOsNotifier>(_ => ExtendFile.Noctua.Infrastructure.Services.Notifications.OsNotifierFactory.ForCurrentSystem());
    }

    private static void AddClaudeCodeServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(_ =>
        {
            var settings = new ClaudeCodeSettings();
            configuration.GetSection(ClaudeCodeSettings.SectionName).Bind(settings);
            return settings;
        });

        // O probe guarda o status em cache entre requisições; o runner é por escopo porque lê o fuso da instância.
        services.AddSingleton<ClaudeEnvironmentProbe>();
        services.AddScoped<IInstanceTimeZoneProvider, InstanceTimeZoneProvider>();
        services.AddSingleton<IClaudeUsageStore, ClaudeUsageStore>();
        services.AddScoped<IClaudeCodeRunner, ClaudeCodeCliRunner>();
    }

    private static void AddWorkspaceServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPathResolver, PathResolver>();
        services.AddSingleton<IFolderPicker, FolderPickerService>();
        services.AddSingleton<IToolProbe, ToolProbe>();
        services.AddSingleton<IGitService>(_ => new GitCliService(configuration["Git:BinaryPath"] ?? "git"));
        services.AddSingleton<IWorktreeManager>(provider => new WorktreeManager(configuration["Git:BinaryPath"] ?? "git", provider.GetService<ILoggerManager>()));
        services.AddSingleton<IPullRequestService>(_ => new GhCliService(configuration["Gh:BinaryPath"] ?? "gh"));
        services.AddSingleton<IPlatformInfo>(_ => new PlatformInfo(configuration["Git:BinaryPath"] ?? "git"));

        // Pasta pessoal e de dados entram também na forma canônica (links resolvidos), porque é
        // com ela que o caminho do espaço de trabalho é comparado.
        services.AddSingleton(provider =>
        {
            var resolver = provider.GetRequiredService<IPathResolver>();
            var paths = provider.GetRequiredService<NoctuaPaths>();
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            static IEnumerable<string> WithCanonical(IPathResolver resolver, string path)
                => string.IsNullOrWhiteSpace(path) ? [] : new[] { path, resolver.Resolve(path).CanonicalPath };

            // No Windows entram também as pastas de sistema e de credenciais do próprio Windows, e a forma canônica delas.
            IReadOnlyList<string> windowsSystem = [], windowsCredentials = [];
            if (OperatingSystem.IsWindows())
                (windowsSystem, windowsCredentials) = SensitivePathPolicy.WindowsProtectedFolders(Environment.GetEnvironmentVariable);

            return new SensitivePathPolicy(
                WithCanonical(resolver, home), WithCanonical(resolver, paths.Root),
                windowsSystem.SelectMany(path => WithCanonical(resolver, path)),
                windowsCredentials.SelectMany(path => WithCanonical(resolver, path)));
        });

        services.AddScoped<IWorkspaceUsageChecker, WorkspaceUsageChecker>();
    }

    private static void AddSecretServices(this IServiceCollection services)
    {
        var dataProtection = services.AddDataProtection().SetApplicationName("Noctua");
        // Windows: as chaves em disco são cifradas pelo DPAPI do usuário (nos outros sistemas, só o acesso restrito à pasta).
        if (OperatingSystem.IsWindows())
            dataProtection.ProtectKeysWithDpapi();
        // Chaves na pasta de dados da instância, resolvida só quando o provedor é criado (NoctuaPaths é lazy).
        services.AddOptions<KeyManagementOptions>().Configure<NoctuaPaths, ILoggerFactory>((options, paths, loggerFactory) =>
        {
            paths.EnsureCreated();
            options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(paths.Keys), loggerFactory);
        });

        services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        services.AddSingleton<ICallbackKeyProvider, FileCallbackKeyProvider>();
        services.AddScoped<ISecretMaskerFactory, SecretMaskerFactory>();
        services.AddScoped<ISecretResolver, SecretResolver>();
        services.AddScoped<ISecretUsageChecker, SecretUsageChecker>();
        services.AddScoped<IModelProfileUsageChecker, ModelProfileUsageChecker>();
        services.AddScoped<IDestinationUsageChecker, DestinationUsageChecker>();
        services.AddScoped<IColumnUsageChecker, ColumnUsageChecker>();
        services.AddSingleton<IModelTestHistory, NullModelTestHistory>();
        services.AddScoped<IEmailSender, MailKitEmailSender>();
    }
}
