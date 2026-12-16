using System.Globalization;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Horário do dia no formato "HH:mm", o mesmo usado nos documentos de automação.</summary>
public static class ClockTime
{
    public static bool TryParse(string? text, out TimeOnly time)
        => TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    public static bool IsValid(string? text) => TryParse(text, out _);
}
