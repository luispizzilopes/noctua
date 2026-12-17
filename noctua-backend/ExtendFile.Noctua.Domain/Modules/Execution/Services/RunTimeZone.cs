using ExtendFile.Noctua.Domain.Modules.Automation.Documents;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

public static class RunTimeZone
{
    /// <summary>O fuso do primeiro gatilho que define um; sem ele, o da instância (RN-G01).</summary>
    public static TimeZoneInfo Of(AutomationDocument definition, TimeZoneInfo instanceZone)
    {
        var id = definition.Triggers?.Select(t => t.TimeZoneId).FirstOrDefault(z => !string.IsNullOrWhiteSpace(z));
        if (id is not null)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                // Cai para o fuso da instância.
            }
        }

        return instanceZone;
    }
}
