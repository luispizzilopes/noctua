using System.Net.Sockets;
using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Enums;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Text;

namespace ExtendFile.Noctua.Infrastructure.Services.Email;

/// <summary>
/// Envia pelo SMTP da conta (MailKit). A senha só existe em <see cref="SmtpConnection"/> durante a chamada; as mensagens de erro
/// nunca a citam, e o texto das exceções do servidor não é repassado cru.
/// </summary>
public class MailKitEmailSender : IEmailSender
{
    /// <summary>Tempo de conexão e de cada comando; um servidor que não responde não pode travar o motor por muito tempo.</summary>
    public const int TimeoutMilliseconds = 20_000;

    private readonly ILoggerManager _logger;

    public MailKitEmailSender(ILoggerManager logger) => _logger = logger.ForContext<MailKitEmailSender>();

    public async Task<ErrorOr<Success>> SendAsync(SmtpConnection connection, OutgoingEmail email, CancellationToken cancellationToken = default)
    {
        MimeMessage message;
        try
        {
            message = BuildMessage(connection, email);
        }
        catch (ParseException)
        {
            return EmailErrors.SendFailed("algum endereço de e-mail é inválido.");
        }

        // A cadeia e o nome do certificado continuam validados; só a consulta de revogação (OCSP/CRL) fica de fora, porque falha
        // com frequência atrás de firewalls e no macOS ("incomplete certificate revocation check") e derrubaria o Gmail e afins.
        using var client = new SmtpClient { Timeout = TimeoutMilliseconds, CheckCertificateRevocation = false };
        try
        {
            await client.ConnectAsync(connection.Host, connection.Port, ToSocketOptions(connection.Security), cancellationToken);

            if (!string.IsNullOrEmpty(connection.Username))
                await client.AuthenticateAsync(connection.Username, connection.Password ?? string.Empty, cancellationToken);

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            return Result.Success;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogWarn(exception, "Falha ao enviar e-mail por {Host}:{Port}.", connection.Host, connection.Port);
            return EmailErrors.SendFailed(Describe(exception, connection));
        }
    }

    private static MimeMessage BuildMessage(SmtpConnection connection, OutgoingEmail email)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(connection.FromName ?? string.Empty, connection.FromAddress));
        foreach (var recipient in email.To)
            message.To.Add(MailboxAddress.Parse(recipient));

        message.Subject = email.Subject;
        message.Body = new TextPart(email.Format == EmailFormat.Html ? TextFormat.Html : TextFormat.Plain) { Text = email.Body };
        return message;
    }

    private static SecureSocketOptions ToSocketOptions(EmailSecurity security) => security switch
    {
        EmailSecurity.None => SecureSocketOptions.None,
        EmailSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
        _ => SecureSocketOptions.StartTls
    };

    private static string Describe(Exception exception, SmtpConnection connection) => exception switch
    {
        AuthenticationException => "o servidor recusou o usuário ou a senha.",
        SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted } => "o servidor recusou algum destinatário.",
        SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted } => "o servidor recusou o remetente.",
        SmtpCommandException => "o servidor recusou a mensagem.",
        NotSupportedException when connection.Security == EmailSecurity.None && !string.IsNullOrEmpty(connection.Username)
            => "o servidor só aceita login numa conexão segura. Troque a segurança para STARTTLS (porta 587) ou SSL/TLS (porta 465).",
        NotSupportedException => "o servidor não oferece login (autenticação). Deixe o usuário em branco ou confira a porta e a segurança.",
        SslHandshakeException => "falha na conexão segura. Confira a porta e o tipo de segurança (STARTTLS na 587, SSL/TLS na 465).",
        TimeoutException or OperationCanceledException => $"o servidor {connection.Host} não respondeu a tempo.",
        SocketException or IOException => $"não foi possível conectar a {connection.Host}:{connection.Port}.",
        ServiceNotAuthenticatedException => "o servidor exige login. Informe usuário e senha.",
        ServiceNotConnectedException or SmtpProtocolException => "a conexão com o servidor foi interrompida. Confira a porta e o tipo de segurança.",
        _ => "erro inesperado no envio. Veja o log para os detalhes."
    };
}
