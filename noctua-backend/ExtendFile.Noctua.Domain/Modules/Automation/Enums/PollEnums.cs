namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Como o intervalo entre consultas cresce (RN-H20).</summary>
public enum PollBackoff
{
    Fixed = 1,
    Exponential = 2
}

/// <summary>O que fazer quando o prazo ou o máximo de consultas vence (RN-H21).</summary>
public enum PollOnExpire
{
    Expire = 1,
    Continue = 2
}
