using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Email.Aggregates;

/// <summary>
/// O e-mail que uma automação envia quando uma execução termina: de qual conta, para quem, em quais resultados e com qual
/// conteúdo. O conteúdo é um modelo cadastrado <b>ou</b> uma mensagem simples escrita aqui. Como as preferências de
/// notificação, não faz parte da definição versionada da automação.
/// </summary>
public class AutomationEmail : AggregateRoot<Guid>
{
    public const int MaxRecipients = 20;
    public const int MessageMaxLength = 20_000;

    public Guid AutomationId { get; private set; }
    public bool Enabled { get; private set; }
    public Guid AccountId { get; private set; }
    public IReadOnlyList<string> Recipients { get; private set; } = [];
    public EmailSendOn SendOn { get; private set; }

    /// <summary>Com modelo: sobrescreve o assunto dele (opcional). Sem modelo: o assunto da mensagem simples.</summary>
    public string? Subject { get; private set; }
    public Guid? TemplateId { get; private set; }

    /// <summary>Mensagem simples (texto), usada quando não há modelo.</summary>
    public string? Message { get; private set; }

    public DateTime? LastSentAtUtc { get; private set; }

    /// <summary>Motivo da última falha de envio; nulo quando o último envio deu certo.</summary>
    public string? LastError { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private AutomationEmail() { }

    public static ErrorOr<AutomationEmail> Create(
        Guid automationId, bool enabled, Guid accountId, IReadOnlyList<string> recipients, EmailSendOn sendOn,
        string? subject, Guid? templateId, string? message, DateTime nowUtc)
    {
        var rule = new AutomationEmail { Id = Guid.NewGuid(), AutomationId = automationId, CreatedAtUtc = nowUtc };
        var applied = rule.Apply(enabled, accountId, recipients, sendOn, subject, templateId, message, nowUtc);
        return applied.IsError ? applied.Errors : rule;
    }

    public ErrorOr<Success> Update(
        bool enabled, Guid accountId, IReadOnlyList<string> recipients, EmailSendOn sendOn,
        string? subject, Guid? templateId, string? message, DateTime nowUtc)
        => Apply(enabled, accountId, recipients, sendOn, subject, templateId, message, nowUtc);

    /// <summary>A execução terminou num resultado em que este envio deve acontecer?</summary>
    public bool ShouldSendFor(RunState state) => state switch
    {
        RunState.Completed or RunState.CompletedWithoutAction => SendOn is EmailSendOn.Always or EmailSendOn.OnSuccess,
        RunState.Failed or RunState.CompletedWithFailures or RunState.Expired => SendOn is EmailSendOn.Always or EmailSendOn.OnFailure,
        RunState.Rejected => SendOn == EmailSendOn.Always,
        _ => false
    };

    public void RecordSent(DateTime nowUtc)
    {
        LastSentAtUtc = nowUtc;
        LastError = null;
    }

    public void RecordFailure(string reason, DateTime nowUtc)
    {
        LastSentAtUtc = nowUtc;
        LastError = reason.Length > 500 ? reason[..500] : reason;
    }

    private ErrorOr<Success> Apply(
        bool enabled, Guid accountId, IReadOnlyList<string> recipients, EmailSendOn sendOn,
        string? subject, Guid? templateId, string? message, DateTime nowUtc)
    {
        var errors = new List<Error>();

        var cleaned = (recipients ?? []).Select(r => r?.Trim() ?? string.Empty).Where(r => r.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var trimmedSubject = string.IsNullOrWhiteSpace(subject) ? null : subject.Trim();
        var trimmedMessage = string.IsNullOrWhiteSpace(message) ? null : message;

        if (cleaned.Count == 0)
            errors.Add(EmailErrors.RecipientsRequired);
        else if (cleaned.Count > MaxRecipients)
            errors.Add(EmailErrors.RecipientsTooMany(MaxRecipients));
        else
            errors.AddRange(cleaned.Where(r => !EmailAddress.IsValid(r)).Select(EmailErrors.RecipientInvalid));

        if (!Enum.IsDefined(sendOn))
            errors.Add(EmailErrors.SendOnInvalid);
        if (trimmedSubject is { Length: > EmailTemplate.SubjectMaxLength } || trimmedSubject?.Any(c => c is '\r' or '\n') == true)
            errors.Add(EmailErrors.SubjectInvalid);

        if (templateId is not null && trimmedMessage is not null)
            errors.Add(EmailErrors.ContentAmbiguous);
        else if (templateId is null && trimmedMessage is null)
            errors.Add(EmailErrors.ContentRequired);
        if (trimmedMessage is { Length: > MessageMaxLength })
            errors.Add(EmailErrors.MessageTooLong);

        if (errors.Count > 0)
            return errors;

        Enabled = enabled;
        AccountId = accountId;
        Recipients = cleaned;
        SendOn = sendOn;
        Subject = trimmedSubject;
        TemplateId = templateId;
        Message = trimmedMessage;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }
}
