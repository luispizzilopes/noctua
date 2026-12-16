using System.Globalization;
using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>
/// Descobre, na mensagem de limite de uso do Claude Code, quando o limite é liberado. Duas formas:
/// <c>...limit reached|1766070000</c> (epoch em segundos, exata) e <c>...resets 3pm (America/Sao_Paulo)</c>
/// (hora local, interpretada no fuso da própria mensagem ou, sem ele, no fuso da instância).
/// </summary>
public static partial class UsageLimitReleaseParser
{
    [GeneratedRegex(@"limit\s+reached\s*\|\s*(?<epoch>\d{9,11})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EpochPattern();

    [GeneratedRegex(
        @"resets?\s+(?:at\s+)?(?:(?<month>[A-Za-z]{3,9})\s+(?<day>\d{1,2})(?:st|nd|rd|th)?\s*(?:,|at|·|∙|-)?\s*)?(?<hour>\d{1,2})(?::(?<minute>\d{2}))?\s*(?<meridiem>am|pm)?(?:\s*\((?<zone>[^)]+)\))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LocalTimePattern();

    public static bool TryParse(string? text, DateTime nowUtc, TimeZoneInfo instanceZone, out DateTime releaseUtc)
    {
        releaseUtc = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var epoch = EpochPattern().Match(text);
        if (epoch.Success && long.TryParse(epoch.Groups["epoch"].Value, CultureInfo.InvariantCulture, out var seconds))
        {
            var candidate = DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
            // Descarta o que não parece uma data de liberação (lixo numérico).
            if (candidate > nowUtc.AddDays(-1) && candidate < nowUtc.AddDays(60))
            {
                releaseUtc = candidate;
                return true;
            }
        }

        var local = LocalTimePattern().Match(text);
        return local.Success && TryParseLocal(local, nowUtc, instanceZone, out releaseUtc);
    }

    private static bool TryParseLocal(Match match, DateTime nowUtc, TimeZoneInfo instanceZone, out DateTime releaseUtc)
    {
        releaseUtc = default;

        if (!int.TryParse(match.Groups["hour"].Value, CultureInfo.InvariantCulture, out var hour))
            return false;
        var minute = match.Groups["minute"].Success ? int.Parse(match.Groups["minute"].Value, CultureInfo.InvariantCulture) : 0;

        var meridiem = match.Groups["meridiem"].Value.ToLowerInvariant();
        if (meridiem.Length > 0)
        {
            if (hour is < 1 or > 12)
                return false;
            hour = hour % 12 + (meridiem == "pm" ? 12 : 0);
        }

        if (hour > 23 || minute > 59)
            return false;
        // "resets 3" sem am/pm nem minutos é ambíguo demais para confiar.
        if (meridiem.Length == 0 && !match.Groups["minute"].Success)
            return false;

        var zone = ResolveZone(match.Groups["zone"].Value, instanceZone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, zone);
        var time = new TimeSpan(hour, minute, 0);

        DateTime candidate;
        if (match.Groups["month"].Success && TryParseMonthDay(match.Groups["month"].Value, match.Groups["day"].Value, localNow.Year, out var date))
        {
            candidate = date + time;
            // "resets Jan 3" visto em dezembro: é do ano que vem.
            if (candidate < localNow.AddDays(-1))
                candidate = candidate.AddYears(1);
        }
        else
        {
            candidate = localNow.Date + time;
            if (candidate <= localNow)
                candidate = candidate.AddDays(1);
        }

        // Horário que não existe no dia da mudança de horário de verão: usa o primeiro instante válido depois.
        if (zone.IsInvalidTime(candidate))
            candidate = candidate.AddHours(1);

        releaseUtc = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(candidate, zone), DateTimeKind.Utc);
        return true;
    }

    private static TimeZoneInfo ResolveZone(string zoneText, TimeZoneInfo fallback)
    {
        var id = zoneText.Trim();
        if (id.Length == 0)
            return fallback;
        if (id.Equals("UTC", StringComparison.OrdinalIgnoreCase) || id.Equals("GMT", StringComparison.OrdinalIgnoreCase))
            return TimeZoneInfo.Utc;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return fallback;
        }
    }

    private static bool TryParseMonthDay(string month, string day, int year, out DateTime date)
    {
        var text = $"{month} {day} {year}";
        var formats = new[] { "MMM d yyyy", "MMMM d yyyy" };
        return DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }
}
