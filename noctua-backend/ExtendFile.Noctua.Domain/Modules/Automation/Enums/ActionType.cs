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
    Email = 8,

    /// <summary>Não chama o Claude: envia uma requisição HTTP e entrega a resposta como retorno da etapa (RN-H01).</summary>
    Http = 9,

    /// <summary>Não chama o Claude: envia uma requisição inicial opcional e consulta um endpoint até uma condição de término (RN-H16).</summary>
    HttpPolling = 10,

    /// <summary>Não chama o Claude: envia uma requisição e espera o serviço chamar de volta uma rota de uso único (RN-H29).</summary>
    HttpCallback = 11
}
