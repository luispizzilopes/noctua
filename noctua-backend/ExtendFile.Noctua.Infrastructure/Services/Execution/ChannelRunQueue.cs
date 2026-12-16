using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>
/// Fila em memória por prioridade (alta, normal, baixa), horário previsto e criação (RN-L03). Um <c>Channel</c> simples não
/// tem prioridade nem deixa pular um item sem perder o lugar, por isso a ordenação é um conjunto ordenado com um sinal
/// de mudança. Reconstruída do banco ao iniciar (<c>RecoverInterruptedRuns</c>).
/// </summary>
public class ChannelRunQueue : IRunQueue
{
    private sealed class QueueOrder : IComparer<QueuedRun>
    {
        public int Compare(QueuedRun? x, QueuedRun? y)
        {
            var byPriority = x!.Priority.CompareTo(y!.Priority);
            if (byPriority != 0) return byPriority;
            var byScheduled = x.ScheduledAtUtc.CompareTo(y.ScheduledAtUtc);
            if (byScheduled != 0) return byScheduled;
            var byCreated = x.CreatedAtUtc.CompareTo(y.CreatedAtUtc);
            return byCreated != 0 ? byCreated : x.RunId.CompareTo(y.RunId);
        }
    }

    private readonly IClock _clock;
    private readonly object _gate = new();
    private readonly SortedSet<QueuedRun> _items = new(new QueueOrder());
    private readonly Dictionary<Guid, QueuedRun> _byId = [];
    private TaskCompletionSource _changed = NewSignal();
    private DateTime? _pausedUntil;

    public ChannelRunQueue(IClock clock)
    {
        _clock = clock;
    }

    public int Count
    {
        get { lock (_gate) return _items.Count; }
    }

    public DateTime? PausedUntilUtc
    {
        get
        {
            lock (_gate)
                return _pausedUntil is { } until && until > _clock.UtcNow ? until : null;
        }
    }

    public void Enqueue(QueuedRun item)
    {
        lock (_gate)
        {
            if (_byId.TryGetValue(item.RunId, out var existing))
                _items.Remove(existing);

            _byId[item.RunId] = item;
            _items.Add(item);
            Notify();
        }
    }

    public bool Remove(Guid runId)
    {
        lock (_gate)
        {
            if (!_byId.Remove(runId, out var existing))
                return false;

            _items.Remove(existing);
            return true;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _items.Clear();
            _byId.Clear();
        }
    }

    public bool TryTake(Func<QueuedRun, bool> canRun, out QueuedRun? item)
    {
        lock (_gate)
        {
            item = null;
            if (_pausedUntil is { } until)
            {
                if (until > _clock.UtcNow)
                    return false;
                _pausedUntil = null;
            }

            foreach (var candidate in _items)
            {
                if (!canRun(candidate))
                    continue;

                _items.Remove(candidate);
                _byId.Remove(candidate.RunId);
                item = candidate;
                return true;
            }

            return false;
        }
    }

    public void PauseUntil(DateTime resumeAtUtc)
    {
        lock (_gate)
        {
            if (_pausedUntil is null || resumeAtUtc > _pausedUntil)
                _pausedUntil = resumeAtUtc;
            Notify();
        }
    }

    public void ClearPause()
    {
        lock (_gate)
        {
            _pausedUntil = null;
            Notify();
        }
    }

    public async Task WaitForChangeAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        Task signal;
        lock (_gate)
            signal = _changed.Task;

        try
        {
            await signal.WaitAsync(timeout, cancellationToken);
        }
        catch (TimeoutException)
        {
        }
    }

    public IReadOnlyList<QueuedRun> Snapshot()
    {
        lock (_gate)
            return _items.ToList();
    }

    private void Notify()
    {
        var previous = _changed;
        _changed = NewSignal();
        previous.TrySetResult();
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
