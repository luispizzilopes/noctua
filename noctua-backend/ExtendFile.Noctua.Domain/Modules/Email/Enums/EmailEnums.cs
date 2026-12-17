namespace ExtendFile.Noctua.Domain.Modules.Email.Enums;

/// <summary>Como a conexão com o servidor SMTP é protegida.</summary>
public enum EmailSecurity
{
    /// <summary>Sem criptografia (só para servidores locais).</summary>
    None = 1,

    /// <summary>Conexão aberta em texto e elevada com STARTTLS (normalmente porta 587).</summary>
    StartTls = 2,

    /// <summary>TLS desde o início da conexão (normalmente porta 465).</summary>
    SslOnConnect = 3
}

public enum EmailFormat
{
    PlainText = 1,
    Html = 2
}

/// <summary>Em quais resultados a automação envia o e-mail.</summary>
public enum EmailSendOn
{
    /// <summary>Qualquer execução que rodou até o fim (concluída ou com falha), exceto as puladas e as canceladas.</summary>
    Always = 1,
    OnSuccess = 2,
    OnFailure = 3
}
