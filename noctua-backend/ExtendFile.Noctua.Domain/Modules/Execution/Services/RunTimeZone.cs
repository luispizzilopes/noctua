using ExtendFile.Noctua.Domain.Common;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

public static class RunTimeZone
{
    /// <summary>O fuso do primeiro gatilho que define um; sem ele, o da instância (RN-G01).</summary>
    public static TimeZoneInfo Of(AutomationDocument definition, TimeZoneInfo instanceZone)
    {
        var id = definition.Triggers?.Select(t => t.TimeZoneId).FirstOrDefault(z => !string.IsNullOrWhiteSpace(z));
        // Fuso desconhecido: cai para o da instância.
        return id is not null ? TimeZoneResolver.FindOr(id, instanceZone) : instanceZone;
    }
}
