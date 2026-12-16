using System.Text.Json;
using ExtendFile.Noctua.Application.Common;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

/// <summary>
/// Log de uma etapa em andamento. Cada evento é mascarado (RN-P10), vai para o arquivo da execução e é transmitido à
/// interface em lotes a cada 250 ms para não inundar o hub (RN-E01, RN-E09).
/// </summary>
public sealed class RunLogSession : IAsyncDisposable
{
    public static readonly TimeSpan BatchInterval = TimeSpan.FromMilliseconds(250);

    private readonly Guid _runId;
    private readonly Guid _stepRunId;
    private readonly int _attempt;
    private readonly ISecretMasker _masker;
    private readonly IRunLogStore _store;
    private readonly IRealtimeNotifier _realtime;
    private readonly IClock _clock;
    private readonly object _gate = new();
    private readonly SemaphoreSlim _flushing = new(1, 1);
    private readonly Timer _timer;
    private List<RunLogEntry> _pending = [];

    public RunLogSession(
        Guid runId, Guid stepRunId, int attempt, ISecretMasker masker, IRunLogStore store, IRealtimeNotifier realtime, IClock clock)
    {
        _runId = runId;
        _stepRunId = stepRunId;
        _attempt = attempt;
        _masker = masker;
        _store = store;
        _realtime = realtime;
        _clock = clock;
        _timer = new Timer(_ => _ = FlushQuietlyAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Add(string type, object payload)
    {
        var entry = new RunLogEntry(_clock.UtcNow, _stepRunId, _attempt, type, MaskedJson(payload));

        lock (_gate)
        {
            _pending.Add(entry);
            // Primeiro evento do lote arma o relógio; os seguintes só se juntam a ele.
            if (_pending.Count == 1)
                _timer.Change(BatchInterval, Timeout.InfiniteTimeSpan);
        }
    }

    public async Task FlushAsync()
    {
        await _flushing.WaitAsync();
        try
        {
            List<RunLogEntry> batch;
            lock (_gate)
            {
                batch = _pending;
                _pending = [];
            }

            if (batch.Count == 0)
                return;

            await _store.AppendAsync(_runId, batch);
            await _realtime.PublishAsync(RealtimeEvents.RunLogAppended, new
            {
                RunId = _runId,
                StepRunId = _stepRunId,
                Entries = batch.Select(e => new { Timestamp = e.TimestampUtc, e.Attempt, e.Type, Payload = JsonDocument.Parse(e.PayloadJson).RootElement })
            });
        }
        finally
        {
            _flushing.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _timer.DisposeAsync();
        await FlushAsync();
        _flushing.Dispose();
    }

    private async Task FlushQuietlyAsync()
    {
        try
        {
            await FlushAsync();
        }
        catch (Exception)
        {
            // O log é de apoio: falha ao gravar um lote não derruba a etapa; o próximo lote ou o fim da etapa tenta de novo.
        }
    }

    /// <summary>Serializa, mascara e garante JSON válido (um segredo que coincida com um literal JSON não pode quebrar a linha).</summary>
    private string MaskedJson(object payload)
    {
        var masked = _masker.Mask(JsonSerializer.Serialize(payload, JsonOptions));
        try
        {
            using var _ = JsonDocument.Parse(masked);
            return masked;
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new { text = masked }, JsonOptions);
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}
