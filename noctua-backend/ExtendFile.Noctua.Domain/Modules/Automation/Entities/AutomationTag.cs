using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>Ligação da automação com uma etiqueta cadastrada (RN-A04, RN-A19).</summary>
public class AutomationTag
{
    public Guid Id { get; private set; }
    public Guid TagId { get; private set; }

    /// <summary>A etiqueta; a infraestrutura carrega junto com a automação.</summary>
    public Tag Tag { get; private set; } = null!;

    /// <summary>Nome exibido da etiqueta.</summary>
    public string Value => Tag.Name;

    private AutomationTag() { }

    internal AutomationTag(Tag tag)
    {
        Id = Guid.NewGuid();
        TagId = tag.Id;
        Tag = tag;
    }
}
