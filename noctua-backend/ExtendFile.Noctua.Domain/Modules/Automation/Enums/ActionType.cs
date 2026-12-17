namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>Tipos de ação: modelos de partida que só definem permissões e retorno esperados (Etapas e cascata).</summary>
public enum ActionType
{
    WebResearch = 1,
    DataCollection = 2,
    Files = 3,
    Code = 4,
    Planning = 5,
    Script = 6,
    Free = 7,

    /// <summary>Não chama o Claude: envia um e-mail com o que as etapas anteriores produziram.</summary>
    Email = 8
}
