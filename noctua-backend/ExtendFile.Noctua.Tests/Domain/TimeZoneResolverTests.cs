using ExtendFile.Noctua.Domain.Common;

namespace ExtendFile.Noctua.Tests.Domain;

public class TimeZoneResolverTests
{
    [Theory]
    [InlineData("America/Sao_Paulo")]
    [InlineData("E. South America Standard Time")]
    public void Both_iana_and_windows_ids_resolve_to_the_same_offset_in_any_system(string id)
    {
        Assert.True(TimeZoneResolver.TryFind(id, out var zone));

        // O Brasil não tem horário de verão desde 2019: sempre UTC-3.
        Assert.Equal(TimeSpan.FromHours(-3), zone.GetUtcOffset(new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData("Marte/Olympus")]
    [InlineData("")]
    [InlineData(null)]
    public void Unknown_ids_are_not_found_and_fall_back(string? id)
    {
        Assert.False(TimeZoneResolver.TryFind(id, out _));
        Assert.Same(TimeZoneInfo.Utc, TimeZoneResolver.FindOr(id, TimeZoneInfo.Utc));
    }
}
