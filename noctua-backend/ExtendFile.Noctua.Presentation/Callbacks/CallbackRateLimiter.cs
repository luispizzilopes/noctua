using System.Collections.Concurrent;

namespace ExtendFile.Noctua.Presentation.Callbacks;

/// <summary>
/// Limite de chamadas à rota pública do callback (RN-H36): por <b>hash do token</b> e por <b>origem</b>, em janelas fixas de 1 minuto,
/// em memória. O <c>X-Forwarded-For</c> não é confiado (decisão do ADR-14): atrás de um túnel a origem é a do túnel, então o limite por
/// token é o que protege a espera e o por origem é só um teto grosseiro. Não há bloqueio do token por falhas: um terceiro poderia
/// inutilizá-lo com uma chamada ruim.
/// </summary>
public sealed class CallbackRateLimiter
{
    private const int MaxEntries = 20_000;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Counter> _counters = new();
    private readonly TimeProvider _time;

    public CallbackRateLimiter(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Conta a chamada e diz se cabe nos dois limites. Token inexistente também gasta a cota da origem.</summary>
    public bool TryAcquire(string origin, string tokenHash, int maxPerOrigin, int maxPerToken)
    {
        var now = _time.GetUtcNow();
        Prune(now);

        var byOrigin = Hit($"o:{origin}", now) <= maxPerOrigin;
        var byToken = Hit($"t:{tokenHash}", now) <= maxPerToken;
        return byOrigin && byToken;
    }

    private int Hit(string key, DateTimeOffset now)
    {
        var counter = _counters.GetOrAdd(key, _ => new Counter());
        lock (counter)
        {
            if (now - counter.WindowStart >= Window)
            {
                counter.WindowStart = now;
                counter.Count = 0;
            }

            return ++counter.Count;
        }
    }

    /// <summary>Tokens inventados por quem sonda a rota não podem crescer a memória sem fim.</summary>
    private void Prune(DateTimeOffset now)
    {
        if (_counters.Count < MaxEntries)
            return;

        foreach (var (key, counter) in _counters)
        {
            lock (counter)
            {
                if (now - counter.WindowStart >= Window)
                    _counters.TryRemove(key, out _);
            }
        }
    }

    private sealed class Counter
    {
        public DateTimeOffset WindowStart = DateTimeOffset.MinValue;
        public int Count;
    }
}
