using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Email.Aggregates;

/// <summary>
/// Modelo de e-mail reutilizável pelas automações: assunto e corpo (texto simples ou HTML) com marcadores como
/// <c>{automacao}</c> e <c>{execucao.estado}</c>, preenchidos no envio (ver <c>EmailRenderer</c>).
/// </summary>
public class EmailTemplate : AggregateRoot<Guid>
{
    public const int NameMaxLength = 80;
    public const int DescriptionMaxLength = 500;
    public const int SubjectMaxLength = 200;
    public const int BodyMaxLength = 100_000;

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public EmailFormat Format { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private EmailTemplate() { }

    public static ErrorOr<EmailTemplate> Create(
        string? name, string? description, string? subject, string? body, EmailFormat format, DateTime nowUtc)
    {
        var template = new EmailTemplate { Id = Guid.NewGuid(), CreatedAtUtc = nowUtc };
        var applied = template.Apply(name, description, subject, body, format, nowUtc);
        return applied.IsError ? applied.Errors : template;
    }

    public ErrorOr<Success> Update(string? name, string? description, string? subject, string? body, EmailFormat format, DateTime nowUtc)
        => Apply(name, description, subject, body, format, nowUtc);

    private ErrorOr<Success> Apply(string? name, string? description, string? subject, string? body, EmailFormat format, DateTime nowUtc)
    {
        var errors = new List<Error>();
        var trimmedName = name?.Trim() ?? string.Empty;
        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        var trimmedSubject = subject?.Trim() ?? string.Empty;

        if (trimmedName.Length is 0 or > NameMaxLength)
            errors.Add(EmailErrors.TemplateNameInvalid);
        if (trimmedDescription is { Length: > DescriptionMaxLength })
            errors.Add(EmailErrors.TemplateDescriptionInvalid);
        if (trimmedSubject.Length == 0)
            errors.Add(EmailErrors.SubjectRequired);
        else if (trimmedSubject.Length > SubjectMaxLength || trimmedSubject.Any(c => c is '\r' or '\n'))
            errors.Add(EmailErrors.SubjectInvalid);
        if (string.IsNullOrWhiteSpace(body))
            errors.Add(EmailErrors.BodyRequired);
        else if (body.Length > BodyMaxLength)
            errors.Add(EmailErrors.BodyTooLong);
        if (!Enum.IsDefined(format))
            errors.Add(EmailErrors.FormatInvalid);

        if (errors.Count > 0)
            return errors;

        Name = trimmedName;
        Description = trimmedDescription;
        Subject = trimmedSubject;
        Body = body!;
        Format = format;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }
}
