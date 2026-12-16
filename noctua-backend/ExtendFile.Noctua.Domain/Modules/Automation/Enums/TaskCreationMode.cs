namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Quando a entrega de resultados cria tarefas (RN-K03).</summary>
public enum TaskCreationMode
{
    PerRun = 1,
    PerStep = 2,
    PerItem = 3,
    OnlyOnExceptions = 4
}
