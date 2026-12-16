using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Clock;

public class SystemClock : IClock
{
    public DateTime UtcNow => TimeProvider.System.GetUtcNow().UtcDateTime;
}
