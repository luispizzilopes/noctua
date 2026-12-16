using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Tests.Support;

public class FakeClock : IClock
{
    public static readonly DateTime DefaultNow = new(2026, 12, 16, 1, 0, 0, DateTimeKind.Utc);

    public DateTime UtcNow { get; private set; }

    public FakeClock(DateTime? utcNow = null)
    {
        UtcNow = utcNow ?? DefaultNow;
    }

    public void Set(DateTime utcNow) => UtcNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);

    public void Advance(TimeSpan delta) => UtcNow = UtcNow.Add(delta);
}
