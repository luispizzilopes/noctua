namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Tipos de campo de retorno (RN-S12, RN-S13).</summary>
public enum ReturnFieldType
{
    Text = 1,
    Number = 2,
    Boolean = 3,
    TextList = 4,
    ObjectList = 5,

    /// <summary>Um texto que é um documento HTML pronto (ex.: o corpo de um e-mail): entra sem escape no e-mail em HTML.</summary>
    Html = 6
}
