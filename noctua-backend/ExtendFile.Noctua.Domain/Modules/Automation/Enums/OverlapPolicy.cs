namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>O que fazer quando o gatilho dispara com a execução anterior ainda rodando (RN-G08).</summary>
public enum OverlapPolicy
{
    Skip = 1,
    Queue = 2,
    CancelPrevious = 3
}
