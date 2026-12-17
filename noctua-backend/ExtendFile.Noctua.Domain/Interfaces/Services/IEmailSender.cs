using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Os dados para abrir a conexão SMTP, com a senha em texto puro: vivem só durante o envio e nunca vão para log (RN-P10).</summary>
public sealed record SmtpConnection(
    string Host, int Port, EmailSecurity Security, string? Username, string? Password, string FromAddress, string? FromName);

public sealed record OutgoingEmail(IReadOnlyList<string> To, string Subject, string Body, EmailFormat Format);

/// <summary>Envia e-mail por SMTP. Falha de rede, de login ou de destinatário volta como erro (nunca exceção) com um motivo legível.</summary>
public interface IEmailSender
{
    Task<ErrorOr<Success>> SendAsync(SmtpConnection connection, OutgoingEmail email, CancellationToken cancellationToken = default);
}
