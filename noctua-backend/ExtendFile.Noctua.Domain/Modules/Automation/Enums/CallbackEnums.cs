namespace ExtendFile.Noctua.Domain.Modules.Automation.Enums;

/// <summary>O que fazer quando o prazo da espera do callback vence (RN-H32).</summary>
public enum CallbackOnExpire
{
    Expire = 1,
    Continue = 2
}

/// <summary>Como o remetente prova quem é (RN-H35): um segredo compartilhado num header ou a assinatura HMAC-SHA256 do corpo.</summary>
public enum CallbackSenderKind
{
    SharedSecret = 1,
    HmacSha256 = 2
}
