using System.Net.Http.Json;
using System.Text.Json;
using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.AdvanceRun;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRun;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// Aplicação real (SQLite, MediatR, eventos) com relógio, executor de etapas e resolvedor falsos e o CLI falso do Claude
/// "pronto". Os jobs ficam desligados: os testes avançam as execuções chamando os commands, como o worker faria.
/// </summary>
public sealed class RunEngineKit : IDisposable
{
    private readonly TempDirectory _temp = new();

    public NoctuaWebApplicationFactory Factory { get; }
    public FakeClock Clock { get; } = new();
    public FakeStepExecutor Executor { get; } = new();
    public ScriptedNextStepResolver Resolver { get; } = new();
    public DomainEventRecorder Events { get; } = new();
    public RecordingOsNotifier OsAlerts { get; } = new();
    public RecordingEmailSender Email { get; } = new();
    public FakeServiceDetector ServiceDetector { get; } = new();
    public HttpClient Client { get; private set; } = null!;
    public string Token { get; private set; } = string.Empty;


    /// <summary>Com o pipeline de etapas de verdade no lugar do executor falso.</summary>
    public sealed record PipelineOptions
    {
        /// <summary>Como o CLI falso se comporta (fixtures, hook...). O padrão devolve a fixture de sucesso.</summary>
        public FakeClaudeOptions? Claude { get; init; }

        /// <summary>Troca o CLI falso por um runner roteirizado.</summary>
        public ScriptedClaudeRunner? Runner { get; init; }

        public bool GhFails { get; init; }

        /// <summary>Mantém o executor de etapas falso (as etapas não chamam o Claude), mas com o CLI falso e o <c>gh</c> falso disponíveis.</summary>
        public bool FakeExecutor { get; init; }

        /// <summary>Liga o <c>RunWorkerJob</c> de verdade (respeita o limite de execuções simultâneas).</summary>
        public bool Worker { get; init; }

        /// <summary>Liga o <c>PollDueJob</c> de verdade, com tique de 1 s; o tempo continua sendo o do <c>FakeClock</c>.</summary>
        public bool PollDue { get; init; }
    }

    private readonly PipelineOptions? _pipeline;

    public FakeClaude? Claude { get; }
    public FakeGh? Gh { get; }
    public TempDirectory Temp => _temp;

    private RunEngineKit(bool worker, bool recovery, bool scheduler, TempDirectory? home, PipelineOptions? pipeline = null)
    {
        _pipeline = pipeline;
        var fake = FakeClaude.Create(_temp, pipeline?.Claude);
        Claude = fake;
        Gh = pipeline is null ? null : FakeGh.Create(_temp, pipeline.GhFails);

        Factory = home is null
            ? Build(worker, recovery, scheduler, fake)
            : Build(worker, recovery, scheduler, fake, home);
    }

    private NoctuaWebApplicationFactory Build(bool worker, bool recovery, bool scheduler, FakeClaude? fake)
        => new()
        {
            EnableRunWorker = worker, EnableRecovery = recovery, EnableScheduler = scheduler, EnablePollDue = _pipeline?.PollDue ?? false,
            ConfigureServices = services => Configure(services, fake)
        };

    private NoctuaWebApplicationFactory Build(bool worker, bool recovery, bool scheduler, FakeClaude? fake, TempDirectory home)
        => new(home)
        {
            EnableRunWorker = worker, EnableRecovery = recovery, EnableScheduler = scheduler,
            ConfigureServices = services => Configure(services, fake)
        };

    private void Configure(IServiceCollection services, FakeClaude? fake)
    {
        if (fake is not null)
            services.AddSingleton(ClaudeTestKit.Settings(fake.ScriptPath));

        services.AddSingleton<INotificationHandler<MissedRunsDetected>>(Events);
        services.RemoveAll<IServiceRegistrationDetector>();
        services.AddSingleton<IServiceRegistrationDetector>(ServiceDetector);
        services.RemoveAll<IOsNotifier>();
        services.AddSingleton<IOsNotifier>(OsAlerts);
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(Email);
        services.RemoveAll<IClock>();
        services.AddSingleton<IClock>(Clock);
        if (_pipeline is null || _pipeline.FakeExecutor)
        {
            services.RemoveAll<IStepExecutor>();
            services.AddSingleton<IStepExecutor>(Executor);
        }

        if (_pipeline is not null)
        {
            if (_pipeline.Runner is { } runner)
            {
                services.RemoveAll<IClaudeCodeRunner>();
                services.AddSingleton<IClaudeCodeRunner>(runner);
            }

            if (Gh is not null)
            {
                services.RemoveAll<IPullRequestService>();
                services.AddSingleton<IPullRequestService>(new ExtendFile.Noctua.Infrastructure.Services.Git.GhCliService(Gh.ScriptPath));
            }
        }
        services.RemoveAll<INextStepResolver>();
        services.AddSingleton<INextStepResolver>(Resolver);
    }

    public static async Task<RunEngineKit> CreateAsync(bool worker = false, bool recovery = false, bool scheduler = false)
    {
        var kit = new RunEngineKit(worker, recovery, scheduler, null);
        kit.Token = await kit.Factory.GetTokenAsync();
        kit.Client = await kit.Factory.CreateAuthenticatedClientAsync(kit.Token);
        return kit;
    }

    /// <summary>A aplicação com o pipeline real de etapas, o CLI falso (ou um runner roteirizado) e o <c>gh</c> falso.</summary>
    public static async Task<RunEngineKit> CreatePipelineAsync(PipelineOptions? options = null)
    {
        var kit = new RunEngineKit(worker: options?.Worker ?? false, recovery: false, scheduler: false, null, options ?? new PipelineOptions());
        kit.Token = await kit.Factory.GetTokenAsync();
        kit.Client = await kit.Factory.CreateAuthenticatedClientAsync(kit.Token);
        return kit;
    }

    /// <summary>Simula reiniciar o Noctua: outra aplicação sobre a mesma pasta de dados (e o mesmo token), com memória nova.</summary>
    public static async Task<RunEngineKit> RestartAsync(RunEngineKit previous, bool worker = false, bool recovery = true, PipelineOptions? pipeline = null)
    {
        var kit = new RunEngineKit(worker, recovery, scheduler: false, previous.Factory.Home, pipeline) { Token = previous.Token };
        kit.Client = await kit.Factory.CreateAuthenticatedClientAsync(kit.Token);
        return kit;
    }

    public void Dispose()
    {
        Client?.Dispose();
        Factory.Dispose();
        _temp.Dispose();
    }

    // ---------- acesso à aplicação

    public async Task<T> SendAsync<T>(IRequest<T> request)
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        using var scope = Factory.Services.CreateScope();
        return await action(scope.ServiceProvider);
    }

    public T Singleton<T>() where T : notnull => Factory.Services.GetRequiredService<T>();

    public async Task<RunResponse> GetRunAsync(Guid id)
    {
        var result = await SendAsync(new GetRunQuery(id));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value;
    }

    public async Task<RunResponse> AdvanceAsync(Guid runId)
    {
        var result = await SendAsync(new AdvanceRunCommand(runId));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return await GetRunAsync(runId);
    }

    /// <summary>Faz o papel do worker uma vez: retira da fila a primeira execução e avança um passo.</summary>
    public async Task<Guid?> AdvanceNextAsync()
    {
        if (!Singleton<IRunQueue>().TryTake(_ => true, out var item) || item is null)
            return null;

        await AdvanceAsync(item.RunId);
        return item.RunId;
    }

    /// <summary>Avança tudo o que está na fila até esvaziar (execuções em espera ficam como estão).</summary>
    public async Task DrainAsync()
    {
        for (var guard = 0; guard < 100 && await AdvanceNextAsync() is not null; guard++)
        {
        }
    }

    public async Task<RunState> StateOfAsync(Guid runId) => (await GetRunAsync(runId)).State;

    // ---------- montagem de automações pela API

    public static Dictionary<string, object?> Step(
        string key, string? instruction = null, string type = "Free", string? to = null, Guid? workspaceId = null,
        bool optional = false, int? maxRetries = null)
        => new()
        {
            ["key"] = key, ["name"] = key.ToUpperInvariant(), ["instruction"] = instruction ?? $"Faça {key}.", ["actionType"] = type,
            ["workspaceId"] = workspaceId, ["optional"] = optional, ["maxRetries"] = maxRetries,
            ["links"] = to is null ? null : new object[] { new { to } }
        };

    /// <summary>Quadro com as colunas pedidas (nome → id), para mapear estados da execução em colunas de entrada.</summary>
    public async Task<(Guid Id, IReadOnlyDictionary<string, Guid> Columns)> CreateBoardWithColumnsAsync(params string[] columns)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/boards", new { name = "Quadro" + Guid.NewGuid().ToString("N")[..4], columns });
        var board = await ReadAsync(response);
        var ids = board.GetProperty("columns").EnumerateArray().ToDictionary(c => c.GetProperty("name").GetString()!, c => c.GetProperty("id").GetGuid());
        return (board.GetProperty("id").GetGuid(), ids);
    }

    public async Task<Guid> CreateTodoListAsync(string name = "Ideias")
    {
        var response = await Client.PostAsJsonAsync("/api/v1/todo-lists", new { name = name + Guid.NewGuid().ToString("N")[..4] });
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    public async Task<Guid> CreateBoardAsync(string name = "Kerdos")
    {
        var response = await Client.PostAsJsonAsync("/api/v1/boards", new { name = name + Guid.NewGuid().ToString("N")[..4] });
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    public async Task<Guid> CreateWorkspaceAsync(string name = "Kerdos")
    {
        var folder = _temp.Combine("ws-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(folder);
        var response = await Client.PostAsJsonAsync("/api/v1/workspaces", new { name = name + Guid.NewGuid().ToString("N")[..4], path = folder });
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    /// <param name="triggers">Padrão: um gatilho manual. Vazio cria um Rascunho que só falta os gatilhos.</param>
    public async Task<Guid> CreateAutomationAsync(
        string? name = null, object[]? steps = null, object[]? triggers = null, object? settings = null, object[]? variables = null,
        bool activate = true, string[]? tags = null, Guid? modelProfileId = null, object? destination = null)
    {
        var document = new Dictionary<string, object?>
        {
            ["name"] = name ?? "Automação " + Guid.NewGuid().ToString("N")[..6],
            ["steps"] = steps ?? [Step("pesquisa", to: "plano"), Step("plano")],
            ["triggers"] = triggers ?? [new { schedule = new { type = "Manual" } }],
            ["destination"] = destination ?? new { kind = "Board", id = await CreateBoardAsync() },
            ["settings"] = settings,
            ["variables"] = variables,
            ["tags"] = tags,
            ["modelProfileId"] = modelProfileId
        };

        var created = await ReadAsync(await Client.PostAsJsonAsync("/api/v1/automations", document));
        var id = created.GetProperty("id").GetGuid();
        if (activate)
            await ReadAsync(await Client.PostAsync($"/api/v1/automations/{id}/activate", null));
        return id;
    }

    public async Task<JsonElement> GetAutomationAsync(Guid id)
        => await ReadAsync(await Client.GetAsync($"/api/v1/automations/{id}"));

    public async Task<string> AutomationStatusAsync(Guid id) => (await GetAutomationAsync(id)).GetProperty("status").GetString()!;

    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {body}");
        using var json = JsonDocument.Parse(body);
        return json.RootElement.Clone();
    }

    public static ErrorOr<T> Ok<T>(T value) => value;
}

public static class RunEngineKitSettings
{
    /// <summary>Altera os limites da instância pela API (mantém o resto dos padrões).</summary>
    public static async Task SetLimitsAsync(this RunEngineKit kit, int maxConcurrentRuns = 2, int failuresToSuspend = 5, int maxRetries = 3)
    {
        var response = await kit.Client.PutAsJsonAsync("/api/v1/settings", new
        {
            timeZoneId = "UTC",
            limits = new
            {
                minIntervalMinutes = 5, maxConcurrentRuns, maxRetries, failuresToSuspend,
                maxItemsPerRepeat = 20, maxRedoCount = 3, approvalDeadlineHours = 24
            },
            retention = new { logDays = 90, notificationDays = 30 },
            quietHours = new { enabled = false, start = "23:00", end = "07:00" },
            dailyDigest = new { enabled = false, time = "08:00" }
        });
        await RunEngineKit.ReadAsync(response);
    }
}

/// <summary>Guarda os eventos de domínio que os testes querem conferir depois do commit.</summary>
public sealed class DomainEventRecorder : INotificationHandler<MissedRunsDetected>
{
    private readonly object _gate = new();
    private readonly List<MissedRunsDetected> _missed = [];

    public IReadOnlyList<MissedRunsDetected> Missed
    {
        get { lock (_gate) return _missed.ToList(); }
    }

    public Task Handle(MissedRunsDetected notification, CancellationToken cancellationToken)
    {
        lock (_gate)
            _missed.Add(notification);
        return Task.CompletedTask;
    }
}

/// <summary>Alertas do sistema operacional que o Noctua pediu, sem exibir nada de verdade.</summary>
public sealed class RecordingOsNotifier : IOsNotifier
{
    private readonly object _gate = new();
    private readonly List<(string Title, string Message)> _alerts = [];

    public IReadOnlyList<(string Title, string Message)> Alerts
    {
        get { lock (_gate) return _alerts.ToList(); }
    }

    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            _alerts.Add((title, message));
        return Task.CompletedTask;
    }
}

/// <summary>Detector de serviço dos testes: nunca olha o HOME de quem roda a suíte.</summary>
public sealed class FakeServiceDetector : IServiceRegistrationDetector
{
    public bool Registered { get; set; }

    public Task<ServiceRegistration> DetectAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new ServiceRegistration(Registered, Registered ? "launchd" : null, null));
}
