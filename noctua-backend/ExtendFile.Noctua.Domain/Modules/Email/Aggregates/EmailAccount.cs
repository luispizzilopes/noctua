using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using ExtendFile.Noctua.Domain.Modules.Email.Services;

namespace ExtendFile.Noctua.Domain.Modules.Email.Aggregates;

/// <summary>
/// Conta de e-mail usada para enviar mensagens das automações: servidor SMTP, usuário e senha. Como no cofre de segredos,
/// o agregado só conhece a senha já cifrada; o texto puro nunca passa por ele (RN-P10).
/// </summary>
public class EmailAccount : AggregateRoot<Guid>
{
    public const int NameMaxLength = 80;
    public const int HostMaxLength = 255;
    public const int FromNameMaxLength = 100;

    public string Name { get; private set; } = string.Empty;
    public string Host { get; private set; } = string.Empty;
    public int Port { get; private set; }
    public EmailSecurity Security { get; private set; }

    /// <summary>Vazio: servidor que aceita envio sem login.</summary>
    public string? Username { get; private set; }
    public string? EncryptedPassword { get; private set; }
    public string FromAddress { get; private set; } = string.Empty;
    public string? FromName { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public bool HasPassword => !string.IsNullOrEmpty(EncryptedPassword);

    private EmailAccount() { }

    public static ErrorOr<EmailAccount> Create(
        string? name, string? host, int port, EmailSecurity security, string? username, string? encryptedPassword,
        string? fromAddress, string? fromName, DateTime nowUtc)
    {
        var account = new EmailAccount { Id = Guid.NewGuid(), CreatedAtUtc = nowUtc };
        var applied = account.Apply(name, host, port, security, username, fromAddress, fromName, nowUtc);
        if (applied.IsError)
            return applied.Errors;

        if (!string.IsNullOrEmpty(encryptedPassword))
            account.EncryptedPassword = encryptedPassword;

        var errors = account.ValidateCredentials();
        return errors.Count > 0 ? errors : account;
    }

    /// <param name="encryptedPassword">Nulo mantém a senha atual; vazio a remove.</param>
    public ErrorOr<Success> Update(
        string? name, string? host, int port, EmailSecurity security, string? username, string? encryptedPassword,
        string? fromAddress, string? fromName, DateTime nowUtc)
    {
        var applied = Apply(name, host, port, security, username, fromAddress, fromName, nowUtc);
        if (applied.IsError)
            return applied.Errors;

        if (encryptedPassword is not null)
            EncryptedPassword = encryptedPassword.Length == 0 ? null : encryptedPassword;

        // Sem usuário não há login: a senha guardada não serve para nada.
        if (string.IsNullOrEmpty(Username))
            EncryptedPassword = null;

        var errors = ValidateCredentials();
        return errors.Count > 0 ? errors : Result.Success;
    }

    private List<Error> ValidateCredentials()
        => string.IsNullOrEmpty(Username) && HasPassword ? [EmailErrors.PasswordWithoutUsername] : [];

    private ErrorOr<Success> Apply(
        string? name, string? host, int port, EmailSecurity security, string? username, string? fromAddress, string? fromName, DateTime nowUtc)
    {
        var errors = new List<Error>();
        var trimmedName = name?.Trim() ?? string.Empty;
        var trimmedHost = host?.Trim() ?? string.Empty;
        var trimmedUser = string.IsNullOrWhiteSpace(username) ? null : username.Trim();
        var trimmedFrom = fromAddress?.Trim() ?? string.Empty;
        var trimmedFromName = string.IsNullOrWhiteSpace(fromName) ? null : fromName.Trim();

        if (trimmedName.Length is 0 or > NameMaxLength)
            errors.Add(EmailErrors.AccountNameInvalid);
        if (trimmedHost.Length is 0 or > HostMaxLength || trimmedHost.Any(char.IsWhiteSpace) || trimmedHost.Contains("://"))
            errors.Add(EmailErrors.HostInvalid);
        if (port is < 1 or > 65535)
            errors.Add(EmailErrors.PortInvalid);
        if (!Enum.IsDefined(security))
            errors.Add(EmailErrors.SecurityInvalid);
        if (trimmedUser is { Length: > EmailAddress.MaxLength })
            errors.Add(EmailErrors.UsernameInvalid);
        if (!EmailAddress.IsValid(trimmedFrom))
            errors.Add(EmailErrors.FromAddressInvalid);
        if (trimmedFromName is { Length: > FromNameMaxLength })
            errors.Add(EmailErrors.FromNameInvalid);

        if (errors.Count > 0)
            return errors;

        Name = trimmedName;
        Host = trimmedHost;
        Port = port;
        Security = security;
        Username = trimmedUser;
        FromAddress = trimmedFrom;
        FromName = trimmedFromName;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }
}
