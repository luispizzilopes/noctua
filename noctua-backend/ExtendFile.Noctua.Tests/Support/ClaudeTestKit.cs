using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

namespace ExtendFile.Noctua.Tests.Support;

public sealed class FixedTimeZoneProvider : IInstanceTimeZoneProvider
{
    private readonly TimeZoneInfo _zone;

    public FixedTimeZoneProvider(TimeZoneInfo? zone = null) => _zone = zone ?? TimeZoneInfo.Utc;

    public Task<TimeZoneInfo> GetAsync(CancellationToken cancellationToken = default) => Task.FromResult(_zone);
}

/// <summary>Montagem do runner e do probe apontando para o CLI falso, e coleta de eventos com teto de tempo.</summary>
public static class ClaudeTestKit
{
    public static ClaudeCodeSettings Settings(string binaryPath, Func<string, string?>? environment = null) => new()
    {
        BinaryPath = binaryPath,
        GetEnvironmentVariable = environment ?? (_ => null),
        QuickCommandTimeout = TimeSpan.FromSeconds(15),
        ModelTestTimeout = TimeSpan.FromSeconds(15)
    };

    public static ClaudeCodeCliRunner Runner(
        ClaudeCodeSettings settings, FakeClock? clock = null, TimeZoneInfo? zone = null)
    {
        clock ??= new FakeClock();
        return new ClaudeCodeCliRunner(settings, new ClaudeEnvironmentProbe(settings, clock), clock, new FixedTimeZoneProvider(zone));
    }

    public static ClaudeInvocation Invocation(string workingDirectory) => new()
    {
        WorkingDirectory = workingDirectory,
        Instruction = "Pesquise as novidades e resuma.",
        Timeout = TimeSpan.FromSeconds(20)
    };

    public static async Task<List<ClaudeEvent>> CollectAsync(
        IAsyncEnumerable<ClaudeEvent> events, TimeSpan? limit = null, CancellationToken cancellationToken = default)
    {
        var collected = new List<ClaudeEvent>();

        async Task ReadAsync()
        {
            await foreach (var claudeEvent in events.WithCancellation(cancellationToken))
                collected.Add(claudeEvent);
        }

        // Teto de segurança: um defeito que trave o runner reprova o teste em vez de travar a suíte.
        await ReadAsync().WaitAsync(limit ?? TimeSpan.FromSeconds(60));
        return collected;
    }

    /// <summary>Espera (sem prender a suíte) até a condição valer.</summary>
    public static async Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan? limit = null)
    {
        var maximum = limit ?? TimeSpan.FromSeconds(8);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (stopwatch.Elapsed < maximum)
        {
            if (condition())
                return true;
            await Task.Delay(50);
        }

        return condition();
    }
}
