namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>O que acontece quando o prazo de uma aprovação vence sem resposta (RN-S09, RN-S26).</summary>
public enum ExpiryAction
{
    /// <summary>A execução termina Expirada (padrão).</summary>
    Expire = 1,

    /// <summary>A aprovação é dada automaticamente e a execução segue. Só vale para etapas sem efeito externo (RN-S27).</summary>
    Continue = 2
}
