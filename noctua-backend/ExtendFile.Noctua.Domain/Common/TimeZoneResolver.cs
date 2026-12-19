namespace ExtendFile.Noctua.Domain.Common;

/// <summary>
/// Acha um fuso horário por identificador IANA (<c>America/Sao_Paulo</c>) ou do Windows (<c>E. South America Standard Time</c>),
/// em qualquer sistema: tenta o id como veio e, se o sistema não o conhece, o equivalente no outro formato. Assim um fuso
/// gravado num sistema continua valendo em outro e nada cai em UTC em silêncio.
/// </summary>
public static class TimeZoneResolver
{
    public static bool TryFind(string? id, out TimeZoneInfo zone)
    {
        zone = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(id))
            return false;

        var wanted = id.Trim();
        if (TryFindExact(wanted, out zone))
            return true;

        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(wanted, out var windowsId) && TryFindExact(windowsId, out zone))
            return true;

        if (TimeZoneInfo.TryConvertWindowsIdToIanaId(wanted, out var ianaId) && TryFindExact(ianaId, out zone))
            return true;

        zone = TimeZoneInfo.Utc;
        return false;
    }

    /// <summary>O fuso, ou <paramref name="fallback"/> se o id não existir.</summary>
    public static TimeZoneInfo FindOr(string? id, TimeZoneInfo fallback) => TryFind(id, out var zone) ? zone : fallback;

    private static bool TryFindExact(string id, out TimeZoneInfo zone)
    {
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            zone = TimeZoneInfo.Utc;
            return false;
        }
    }
}
