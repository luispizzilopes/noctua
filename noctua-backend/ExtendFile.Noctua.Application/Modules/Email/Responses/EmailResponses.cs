using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;

namespace ExtendFile.Noctua.Application.Modules.Email.Responses;

/// <summary>Nunca carrega a senha, nem cifrada (RN-P10).</summary>
/// <param name="HasPassword">A conta tem senha guardada.</param>
/// <param name="Readable">Falso quando a senha guardada não pode ser decifrada com as chaves desta máquina.</param>
public record EmailAccountResponse(
    Guid Id,
    string Name,
    string Host,
    int Port,
    EmailSecurity Security,
    string? Username,
    bool HasPassword,
    bool Readable,
    string FromAddress,
    string? FromName,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static EmailAccountResponse From(EmailAccount account, bool readable) => new(
        account.Id, account.Name, account.Host, account.Port, account.Security, account.Username,
        account.HasPassword, readable, account.FromAddress, account.FromName, account.CreatedAtUtc, account.UpdatedAtUtc);
}

public record EmailTemplateResponse(
    Guid Id,
    string Name,
    string? Description,
    string Subject,
    string Body,
    EmailFormat Format,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static EmailTemplateResponse From(EmailTemplate template) => new(
        template.Id, template.Name, template.Description, template.Subject, template.Body, template.Format,
        template.CreatedAtUtc, template.UpdatedAtUtc);
}

/// <summary>O assunto e o corpo já com os marcadores trocados por dados de exemplo.</summary>
public record EmailPreviewResponse(string Subject, string Body, EmailFormat Format);

public record AutomationEmailResponse(
    Guid AutomationId,
    bool Enabled,
    Guid AccountId,
    IReadOnlyList<string> Recipients,
    EmailSendOn SendOn,
    string? Subject,
    Guid? TemplateId,
    string? Message,
    DateTime? LastSentAtUtc,
    string? LastError)
{
    public static AutomationEmailResponse From(AutomationEmail rule) => new(
        rule.AutomationId, rule.Enabled, rule.AccountId, rule.Recipients, rule.SendOn, rule.Subject, rule.TemplateId,
        rule.Message, rule.LastSentAtUtc, rule.LastError);
}
