using ExtendFile.Noctua.Domain.Modules.Email.Enums;

namespace ExtendFile.Noctua.Application.Modules.Email.Requests;

/// <param name="Password">Texto puro, enviado só aqui; nenhuma resposta o devolve. Na edição, nulo mantém a senha atual e vazio a remove.</param>
public record EmailAccountRequest(
    string Name,
    string Host,
    int Port,
    EmailSecurity Security,
    string? Username,
    string? Password,
    string FromAddress,
    string? FromName);

/// <param name="To">Quem recebe a mensagem de teste.</param>
public record TestEmailAccountRequest(string To);

public record EmailTemplateRequest(string Name, string? Description, string Subject, string Body, EmailFormat Format);

public record PreviewEmailTemplateRequest(string Subject, string Body, EmailFormat Format);

/// <param name="TemplateId">Use o modelo ou a <paramref name="Message"/>, nunca os dois.</param>
/// <param name="Subject">Com modelo, sobrescreve o assunto dele (opcional). Sem modelo, é o assunto da mensagem (padrão: "{automacao} — {execucao.estado}").</param>
/// <param name="Message">Mensagem simples em texto, com os mesmos marcadores dos modelos.</param>
public record AutomationEmailRequest(
    bool Enabled,
    Guid AccountId,
    IReadOnlyList<string> Recipients,
    EmailSendOn SendOn,
    string? Subject,
    Guid? TemplateId,
    string? Message);
