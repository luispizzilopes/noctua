namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>Etiqueta livre para organização e filtro (RN-A04).</summary>
public class AutomationTag
{
    public Guid Id { get; private set; }
    public string Value { get; private set; } = string.Empty;

    private AutomationTag() { }

    internal AutomationTag(string value)
    {
        Id = Guid.NewGuid();
        Value = value;
    }
}
