namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Os seis tipos de gatilho (Gatilhos e agendamentos).</summary>
public enum TriggerType
{
    Interval = 1,
    FixedTimes = 2,
    OneTime = 3,
    Cron = 4,
    Manual = 5,
    Chained = 6
}
